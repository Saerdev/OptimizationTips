// The harness builds the model's parameters and the gradients of a few mini-batches, then runs
// the optimizer. It's identical for every level, so the timings compare like with like.
// Setup is not timed; Execute is.

// Parameters: every weight of the model, flattened into one buffer (what model.parameters()
// hands the optimizer after flattening). Gradients: one gradient per mini-batch; the training
// loop cycles through them, so the optimizer sees realistic, changing gradients.
public sealed record Input(float[] Parameters, float[][] Gradients, int Steps);

public static class Harness
{
    public const int Steps = 10;      // optimizer steps per Execute call
    public const int Batches = 4;     // distinct mini-batch gradients, used in turn

    // size = number of trainable parameters.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var parameters = new float[size];
        for (int i = 0; i < size; i++)
            parameters[i] = (float)((random.NextDouble() * 2 - 1) * 0.05);  // small random init

        var gradients = new float[Batches][];
        for (int b = 0; b < Batches; b++)
        {
            var g = new float[size];
            for (int i = 0; i < size; i++)
            {
                // A consistent pull towards zero plus mini-batch noise; some weights get tiny gradients.
                double noise = (random.NextDouble() * 2 - 1) * 0.02;
                double scale = i % 10 == 0 ? 0.001 : 1.0;
                g[i] = (float)((parameters[i] * 0.5 + noise) * scale);
            }
            gradients[b] = g;
        }
        return new Input(parameters, gradients, Steps);
    }

    public static float[] Execute(Input input) =>
        Training.Run(input.Parameters, input.Gradients, input.Steps);

    public static string Describe(float[] parameters)
    {
        double sum = 0, sumOfSquares = 0, checksum = 0;
        for (int i = 0; i < parameters.Length; i++)
        {
            double p = parameters[i];
            sum += p;
            sumOfSquares += p * p;
            checksum += p * (i % 7 + 1);
        }
        return $"{parameters.Length} parameters after {Steps} AdamW steps, sum {sum:F6}, " +
               $"sum of squares {sumOfSquares:F6}, p[0] {parameters[0]:G9}, checksum {checksum:F6}";
    }
}
