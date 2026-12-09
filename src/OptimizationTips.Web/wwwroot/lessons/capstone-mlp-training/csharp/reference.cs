// The same network, the same training run and the same arithmetic, without the toolkit:
// flat arrays for weights, gradients and activations, allocated once; the forward and backward
// passes written out by hand for the three layers, a whole batch at a time; batches as ranges of
// the shuffled order over one flat copy of the data; inner loops that keep blocks of 8 or 16 results in
// local variables; and no multiplications by the zeros that ReLU produces (about half of every
// hidden layer, and of its gradient).
//
// Every floating-point sum adds the same terms in the same order as the starting code (no fused
// multiply-add, no reordering), so the losses and the test accuracy come out exactly the same.
// Skipping a term that is exactly zero doesn't change a sum: x + 0 is x, and every sum here
// starts at +0, which adding a zero of either sign leaves at +0.

public static class Trainer
{
    // Which entries of a batch-sized matrix m (row b = sample b, `width` columns) are not zero.
    // Rows: for sample b, the columns i with m[b, i] != 0, in order.
    // Columns: for column i, the samples b with m[b, i] != 0, in order.
    // The kernels that write m fill these lists as they go, so they cost no extra pass.
    sealed class NonZeros
    {
        public readonly int Width, Capacity;
        public readonly int[] RowIndex, RowCount, ColIndex, ColCount;

        public NonZeros(int capacity, int width)
        {
            Width = width;
            Capacity = capacity;
            RowIndex = new int[capacity * width];
            RowCount = new int[capacity];
            ColIndex = new int[width * capacity];
            ColCount = new int[width];
        }

        // For the input features, which no kernel writes. No branches: always write the
        // position, and only move on when the entry isn't zero.
        public void Build(double[] m, int count)
        {
            Array.Clear(ColCount);
            for (int b = 0; b < count; b++)
            {
                int at = b * Width, c = 0;
                for (int i = 0; i < Width; i++)
                {
                    int nonZero = m[at + i] != 0 ? 1 : 0;
                    RowIndex[at + c] = i;
                    c += nonZero;
                    ColIndex[i * Capacity + ColCount[i]] = b;
                    ColCount[i] += nonZero;
                }
                RowCount[b] = c;
            }
        }
    }

    // One dense layer. W[i * Out + o] connects input i to output o (the same layout as the
    // starting code's tensors).
    sealed class Dense
    {
        public readonly int In, Out;
        public readonly double[] W, B, GradW, GradB;

        public Dense(DenseInit init)
        {
            In = init.Weights.Length;
            Out = init.Bias.Length;
            W = new double[In * Out];
            for (int i = 0; i < In; i++) init.Weights[i].CopyTo(W, i * Out);
            B = (double[])init.Bias.Clone();
            GradW = new double[In * Out];
            GradB = new double[Out];
        }

        // output = input · W + B for `count` samples, then ReLU if `active` is given (and the
        // list of each sample's non-zero outputs goes into `active`). Each output starts at 0 and
        // adds input[i] * W[i, o] for i = 0, 1, 2, ..., then the bias: the same order as
        // Tensor.MatMul followed by "+", minus the terms where input[i] is zero (the `nz` lists).
        // Sixteen outputs at a time live in local variables for the whole loop over i: each input
        // loaded is used 16 times, and the sums are independent, so the CPU works on all of
        // them at once instead of waiting for one long chain of additions.
        public unsafe void Forward(double[] input, NonZeros nz, double[] output, NonZeros active, int count)
        {
            int nIn = In, nOut = Out;
            bool relu = active != null;
            int[] activeIndex = relu ? active.RowIndex : nz.RowIndex; // only written when relu
            fixed (double* pIn = input, pOut = output, pW = W, pB = B)
            fixed (int* pIdx = nz.RowIndex, pAct = activeIndex)
            {
                for (int b = 0; b < count; b++)
                {
                    double* x = pIn + b * nIn, res = pOut + b * nOut;
                    int* idx = pIdx + b * nIn, act = pAct + b * nOut;
                    int m = nz.RowCount[b], o = 0, n = 0;
                    for (; o + 16 <= nOut; o += 16)
                    {
                        double c0 = 0, c1 = 0, c2 = 0, c3 = 0, c4 = 0, c5 = 0, c6 = 0, c7 = 0;
                        double c8 = 0, c9 = 0, c10 = 0, c11 = 0, c12 = 0, c13 = 0, c14 = 0, c15 = 0;
                        double* w = pW + o;
                        for (int k = 0; k < m; k++)
                        {
                            int i = idx[k];
                            double v = x[i];
                            double* r = w + i * nOut;
                            c0 += v * r[0]; c1 += v * r[1]; c2 += v * r[2]; c3 += v * r[3];
                            c4 += v * r[4]; c5 += v * r[5]; c6 += v * r[6]; c7 += v * r[7];
                            c8 += v * r[8]; c9 += v * r[9]; c10 += v * r[10]; c11 += v * r[11];
                            c12 += v * r[12]; c13 += v * r[13]; c14 += v * r[14]; c15 += v * r[15];
                        }
                        double* bias = pB + o;
                        c0 += bias[0]; c1 += bias[1]; c2 += bias[2]; c3 += bias[3];
                        c4 += bias[4]; c5 += bias[5]; c6 += bias[6]; c7 += bias[7];
                        c8 += bias[8]; c9 += bias[9]; c10 += bias[10]; c11 += bias[11];
                        c12 += bias[12]; c13 += bias[13]; c14 += bias[14]; c15 += bias[15];
                        if (relu)
                        {
                            // ReLU, and append the outputs that stay non-zero (branch-free).
                            c0 = c0 > 0 ? c0 : 0; act[n] = o; n += c0 != 0 ? 1 : 0;
                            c1 = c1 > 0 ? c1 : 0; act[n] = o + 1; n += c1 != 0 ? 1 : 0;
                            c2 = c2 > 0 ? c2 : 0; act[n] = o + 2; n += c2 != 0 ? 1 : 0;
                            c3 = c3 > 0 ? c3 : 0; act[n] = o + 3; n += c3 != 0 ? 1 : 0;
                            c4 = c4 > 0 ? c4 : 0; act[n] = o + 4; n += c4 != 0 ? 1 : 0;
                            c5 = c5 > 0 ? c5 : 0; act[n] = o + 5; n += c5 != 0 ? 1 : 0;
                            c6 = c6 > 0 ? c6 : 0; act[n] = o + 6; n += c6 != 0 ? 1 : 0;
                            c7 = c7 > 0 ? c7 : 0; act[n] = o + 7; n += c7 != 0 ? 1 : 0;
                            c8 = c8 > 0 ? c8 : 0; act[n] = o + 8; n += c8 != 0 ? 1 : 0;
                            c9 = c9 > 0 ? c9 : 0; act[n] = o + 9; n += c9 != 0 ? 1 : 0;
                            c10 = c10 > 0 ? c10 : 0; act[n] = o + 10; n += c10 != 0 ? 1 : 0;
                            c11 = c11 > 0 ? c11 : 0; act[n] = o + 11; n += c11 != 0 ? 1 : 0;
                            c12 = c12 > 0 ? c12 : 0; act[n] = o + 12; n += c12 != 0 ? 1 : 0;
                            c13 = c13 > 0 ? c13 : 0; act[n] = o + 13; n += c13 != 0 ? 1 : 0;
                            c14 = c14 > 0 ? c14 : 0; act[n] = o + 14; n += c14 != 0 ? 1 : 0;
                            c15 = c15 > 0 ? c15 : 0; act[n] = o + 15; n += c15 != 0 ? 1 : 0;
                        }
                        res[o] = c0; res[o + 1] = c1; res[o + 2] = c2; res[o + 3] = c3;
                        res[o + 4] = c4; res[o + 5] = c5; res[o + 6] = c6; res[o + 7] = c7;
                        res[o + 8] = c8; res[o + 9] = c9; res[o + 10] = c10; res[o + 11] = c11;
                        res[o + 12] = c12; res[o + 13] = c13; res[o + 14] = c14; res[o + 15] = c15;
                    }
                    for (; o + 4 <= nOut; o += 4)
                    {
                        double c0 = 0, c1 = 0, c2 = 0, c3 = 0;
                        double* w = pW + o;
                        for (int k = 0; k < m; k++)
                        {
                            int i = idx[k];
                            double v = x[i];
                            double* r = w + i * nOut;
                            c0 += v * r[0]; c1 += v * r[1]; c2 += v * r[2]; c3 += v * r[3];
                        }
                        double* bias = pB + o;
                        c0 += bias[0]; c1 += bias[1]; c2 += bias[2]; c3 += bias[3];
                        if (relu)
                        {
                            c0 = c0 > 0 ? c0 : 0; act[n] = o; n += c0 != 0 ? 1 : 0;
                            c1 = c1 > 0 ? c1 : 0; act[n] = o + 1; n += c1 != 0 ? 1 : 0;
                            c2 = c2 > 0 ? c2 : 0; act[n] = o + 2; n += c2 != 0 ? 1 : 0;
                            c3 = c3 > 0 ? c3 : 0; act[n] = o + 3; n += c3 != 0 ? 1 : 0;
                        }
                        res[o] = c0; res[o + 1] = c1; res[o + 2] = c2; res[o + 3] = c3;
                    }
                    for (; o < nOut; o++)
                    {
                        double s = 0;
                        for (int k = 0; k < m; k++) s += x[idx[k]] * pW[idx[k] * nOut + o];
                        s += pB[o];
                        if (relu)
                        {
                            s = s > 0 ? s : 0;
                            act[n] = o;
                            n += s != 0 ? 1 : 0;
                        }
                        res[o] = s;
                    }
                    if (relu) active.RowCount[b] = n;
                }
            }
        }

        // Add the batch's gradients: GradB[o] += dOut[b, o] and GradW[i, o] += input[b, i] * dOut[b, o],
        // for b = 0, 1, 2, ... in batch order (the order the starting code adds them, sample by sample),
        // skipping the samples where dOut[b, o] is zero (the column lists of `nz`). Gradient elements
        // GradW[i..i+15, o] are loaded once, get all the samples' contributions in local variables,
        // and are stored once.
        public unsafe void AccumulateGradients(double[] input, double[] dOut, NonZeros nz, int count)
        {
            int nIn = In, nOut = Out, capacity = nz.Capacity;
            fixed (double* pIn = input, pD = dOut, pG = GradW, pGB = GradB)
            fixed (int* pIdx = nz.ColIndex)
            {
                for (int o = 0; o < nOut; o++)
                {
                    double s = pGB[o];
                    for (int b = 0; b < count; b++) s += pD[b * nOut + o];
                    pGB[o] = s;
                }

                for (int o = 0; o < nOut; o++)
                {
                    int* idx = pIdx + o * capacity;
                    int m = nz.ColCount[o], i = 0;
                    double* d = pD + o, g = pG + o;
                    for (; i + 16 <= nIn; i += 16)
                    {
                        double* gi = g + i * nOut;
                        double c0 = gi[0], c1 = gi[nOut], c2 = gi[2 * nOut], c3 = gi[3 * nOut];
                        double c4 = gi[4 * nOut], c5 = gi[5 * nOut], c6 = gi[6 * nOut], c7 = gi[7 * nOut];
                        double c8 = gi[8 * nOut], c9 = gi[9 * nOut], c10 = gi[10 * nOut], c11 = gi[11 * nOut];
                        double c12 = gi[12 * nOut], c13 = gi[13 * nOut], c14 = gi[14 * nOut], c15 = gi[15 * nOut];
                        double* x = pIn + i;
                        for (int k = 0; k < m; k++)
                        {
                            int b = idx[k];
                            double v = d[b * nOut];
                            double* r = x + b * nIn;
                            c0 += r[0] * v; c1 += r[1] * v; c2 += r[2] * v; c3 += r[3] * v;
                            c4 += r[4] * v; c5 += r[5] * v; c6 += r[6] * v; c7 += r[7] * v;
                            c8 += r[8] * v; c9 += r[9] * v; c10 += r[10] * v; c11 += r[11] * v;
                            c12 += r[12] * v; c13 += r[13] * v; c14 += r[14] * v; c15 += r[15] * v;
                        }
                        gi[0] = c0; gi[nOut] = c1; gi[2 * nOut] = c2; gi[3 * nOut] = c3;
                        gi[4 * nOut] = c4; gi[5 * nOut] = c5; gi[6 * nOut] = c6; gi[7 * nOut] = c7;
                        gi[8 * nOut] = c8; gi[9 * nOut] = c9; gi[10 * nOut] = c10; gi[11 * nOut] = c11;
                        gi[12 * nOut] = c12; gi[13 * nOut] = c13; gi[14 * nOut] = c14; gi[15 * nOut] = c15;
                    }
                    for (; i + 8 <= nIn; i += 8)
                    {
                        double* gi = g + i * nOut;
                        double c0 = gi[0], c1 = gi[nOut], c2 = gi[2 * nOut], c3 = gi[3 * nOut];
                        double c4 = gi[4 * nOut], c5 = gi[5 * nOut], c6 = gi[6 * nOut], c7 = gi[7 * nOut];
                        double* x = pIn + i;
                        for (int k = 0; k < m; k++)
                        {
                            int b = idx[k];
                            double v = d[b * nOut];
                            double* r = x + b * nIn;
                            c0 += r[0] * v; c1 += r[1] * v; c2 += r[2] * v; c3 += r[3] * v;
                            c4 += r[4] * v; c5 += r[5] * v; c6 += r[6] * v; c7 += r[7] * v;
                        }
                        gi[0] = c0; gi[nOut] = c1; gi[2 * nOut] = c2; gi[3 * nOut] = c3;
                        gi[4 * nOut] = c4; gi[5 * nOut] = c5; gi[6 * nOut] = c6; gi[7 * nOut] = c7;
                    }
                    for (; i < nIn; i++)
                    {
                        double s = g[i * nOut];
                        for (int k = 0; k < m; k++) s += pIn[idx[k] * nIn + i] * d[idx[k] * nOut];
                        g[i * nOut] = s;
                    }
                }
            }
        }

        // The gradient at the input, for every sample of the batch, times the ReLU mask of the
        // layer below: dIn[b, i] = (sum over o of dOut[b, o] * W[i, o]) * (z[b, i] > 0 ? 1 : 0),
        // each sum starting at 0 and adding o = 0, 1, 2, ... The mask is 0 wherever the layer
        // below's activation is 0, so only the inputs in `active` (the non-zero activations, the
        // lists the forward pass made) are computed at all, eight at a time, and the sum skips the
        // o where dOut[b, o] is zero. The non-zero results are listed in `nzIn` on the way out.
        public unsafe void InputGradients(double[] dOut, NonZeros nzOut, NonZeros active, double[] dIn, NonZeros nzIn, int count)
        {
            int nIn = In, nOut = Out, capacity = nzIn.Capacity;
            Array.Clear(dIn, 0, count * nIn);
            Array.Clear(nzIn.ColCount);
            fixed (double* pD = dOut, pDIn = dIn, pW = W)
            fixed (int* pIdx = nzOut.RowIndex, pAct = active.RowIndex, pRows = nzIn.RowIndex, pCols = nzIn.ColIndex, pColCount = nzIn.ColCount)
            {
                for (int b = 0; b < count; b++)
                {
                    double* d = pD + b * nOut, res = pDIn + b * nIn;
                    int* idx = pIdx + b * nOut, act = pAct + b * nIn, rows = pRows + b * nIn;
                    int m = nzOut.RowCount[b], n = active.RowCount[b], j = 0;
                    for (; j + 8 <= n; j += 8)
                    {
                        double* w0 = pW + act[j] * nOut, w1 = pW + act[j + 1] * nOut;
                        double* w2 = pW + act[j + 2] * nOut, w3 = pW + act[j + 3] * nOut;
                        double* w4 = pW + act[j + 4] * nOut, w5 = pW + act[j + 5] * nOut;
                        double* w6 = pW + act[j + 6] * nOut, w7 = pW + act[j + 7] * nOut;
                        double c0 = 0, c1 = 0, c2 = 0, c3 = 0, c4 = 0, c5 = 0, c6 = 0, c7 = 0;
                        for (int k = 0; k < m; k++)
                        {
                            int o = idx[k];
                            double g = d[o];
                            c0 += g * w0[o]; c1 += g * w1[o]; c2 += g * w2[o]; c3 += g * w3[o];
                            c4 += g * w4[o]; c5 += g * w5[o]; c6 += g * w6[o]; c7 += g * w7[o];
                        }
                        res[act[j]] = c0; res[act[j + 1]] = c1; res[act[j + 2]] = c2; res[act[j + 3]] = c3;
                        res[act[j + 4]] = c4; res[act[j + 5]] = c5; res[act[j + 6]] = c6; res[act[j + 7]] = c7;
                    }
                    for (; j < n; j++)
                    {
                        double* w = pW + act[j] * nOut;
                        double s = 0;
                        for (int k = 0; k < m; k++) s += d[idx[k]] * w[idx[k]];
                        res[act[j]] = s;
                    }

                    // List the non-zero results, by sample and by input (branch-free).
                    int c = 0;
                    for (j = 0; j < n; j++)
                    {
                        int i = act[j];
                        int nonZero = res[i] != 0 ? 1 : 0;
                        rows[c] = i;
                        c += nonZero;
                        pCols[i * capacity + pColCount[i]] = b;
                        pColCount[i] += nonZero;
                    }
                    nzIn.RowCount[b] = c;
                }
            }
        }

        // SGD step with the batch's summed gradients, clearing them for the next batch in the same pass.
        public unsafe void Step(double scale)
        {
            fixed (double* w = W, g = GradW, bias = B, gb = GradB)
            {
                for (int k = 0, n = In * Out; k < n; k++) { w[k] = w[k] - g[k] * scale; g[k] = 0; }
                for (int o = 0; o < Out; o++) { bias[o] = bias[o] - gb[o] * scale; gb[o] = 0; }
            }
        }
    }

    public static TrainingReport Train(TrainingJob job)
    {
        var l1 = new Dense(job.Layers[0]);
        var l2 = new Dense(job.Layers[1]);
        var l3 = new Dense(job.Layers[2]);
        int features = l1.In, h1 = l1.Out, h2 = l2.Out, classes = l3.Out;
        int n = job.TrainFeatures.Length, batchSize = job.BatchSize;

        // The training set in one flat array: sample s is x[s * features ..].
        var x = new double[n * features];
        for (int s = 0; s < n; s++) job.TrainFeatures[s].CopyTo(x, s * features);

        // Buffers for one batch (row b = the b-th sample of the batch), allocated once, each with
        // the lists of its non-zero entries.
        var input = new double[batchSize * features];
        var a1 = new double[batchSize * h1];
        var a2 = new double[batchSize * h2];
        var logits = new double[batchSize * classes];
        var probabilities = new double[classes];
        var dLogits = new double[batchSize * classes];
        var d2 = new double[batchSize * h2];
        var d1 = new double[batchSize * h1];
        var nzInput = new NonZeros(batchSize, features);
        var nzA1 = new NonZeros(batchSize, h1);
        var nzA2 = new NonZeros(batchSize, h2);
        var nzLogits = new NonZeros(batchSize, classes);
        var nzD2 = new NonZeros(batchSize, h2);
        var nzD1 = new NonZeros(batchSize, h1);

        var random = new Random(job.ShuffleSeed);
        var order = new int[n];
        var epochLosses = new double[job.Epochs];

        for (int epoch = 0; epoch < job.Epochs; epoch++)
        {
            // The same shuffle as the starting code, with the same calls to the same Random.
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            double lossSum = 0;
            for (int start = 0; start < n; start += batchSize)
            {
                int count = Math.Min(batchSize, n - start);

                // Gather the batch, then the forward pass layer by layer for the whole batch.
                for (int b = 0; b < count; b++)
                    Array.Copy(x, order[start + b] * features, input, b * features, features);
                nzInput.Build(input, count);
                l1.Forward(input, nzInput, a1, nzA1, count);
                l2.Forward(a1, nzA1, a2, nzA2, count);
                l3.Forward(a2, nzA2, logits, null, count);

                // Softmax cross-entropy with the same operations as the toolkit's node; the
                // gradient at the logits is probabilities - one-hot target.
                for (int b = 0; b < count; b++)
                {
                    int label = job.TrainLabels[order[start + b]];
                    int row = b * classes;
                    double max = double.NegativeInfinity;
                    for (int c = 0; c < classes; c++) if (logits[row + c] > max) max = logits[row + c];
                    double total = 0;
                    for (int c = 0; c < classes; c++) total += probabilities[c] = Math.Exp(logits[row + c] - max);
                    for (int c = 0; c < classes; c++)
                    {
                        double p = probabilities[c] / total;
                        dLogits[row + c] = c == label ? p - 1 : p;
                        if (c == label) lossSum += -Math.Log(p);
                    }
                }

                // Backward pass, layer by layer for the whole batch. The ReLU masks are folded into
                // the input gradients: only the inputs whose activation wasn't zero get computed.
                nzLogits.Build(dLogits, count);
                l3.AccumulateGradients(a2, dLogits, nzLogits, count);
                l3.InputGradients(dLogits, nzLogits, nzA2, d2, nzD2, count);
                l2.AccumulateGradients(a1, d2, nzD2, count);
                l2.InputGradients(d2, nzD2, nzA1, d1, nzD1, count);
                l1.AccumulateGradients(input, d1, nzD1, count);

                double scale = job.LearningRate / count;
                l1.Step(scale);
                l2.Step(scale);
                l3.Step(scale);
            }
            epochLosses[epoch] = lossSum / n;
        }

        // Test accuracy: the same forward pass in batches, no gradients.
        int correct = 0, tests = job.TestFeatures.Length;
        for (int start = 0; start < tests; start += batchSize)
        {
            int count = Math.Min(batchSize, tests - start);
            for (int b = 0; b < count; b++) job.TestFeatures[start + b].CopyTo(input, b * features);
            nzInput.Build(input, count);
            l1.Forward(input, nzInput, a1, nzA1, count);
            l2.Forward(a1, nzA1, a2, nzA2, count);
            l3.Forward(a2, nzA2, logits, null, count);
            for (int b = 0; b < count; b++)
            {
                int row = b * classes, predicted = 0;
                for (int c = 1; c < classes; c++)
                    if (logits[row + c] > logits[row + predicted]) predicted = c;
                if (predicted == job.TestLabels[start + b]) correct++;
            }
        }
        return new TrainingReport(epochLosses, correct, tests);
    }
}
