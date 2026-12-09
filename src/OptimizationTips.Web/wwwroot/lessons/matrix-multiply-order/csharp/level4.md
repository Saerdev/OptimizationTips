### Quantized weights: four outputs per multiply

This model is **quantized**: every weight and every embedding is a whole number from -8 to 8, as in a 4- or 8-bit model. One product is then at most 64 in size, and a sum of 256 of them stays between -16,384 and 16,384, which fits in a signed 16-bit number. A 64-bit integer has room for four 16-bit **lanes**. So pack four neighbouring weights into one integer:

```
packed = b0 + b1·2¹⁶ + b2·2³² + b3·2⁴⁸
a × packed = a·b0 + (a·b1)·2¹⁶ + (a·b2)·2³² + (a·b3)·2⁴⁸
```

One integer multiply-add now updates four outputs at once, each in its own lane. As long as every lane's running sum stays within -32,768..32,767, the lanes never spill into each other. Negative numbers work too: the lanes just "borrow" from each other, and unpacking undoes that.

```csharp
long lane = (s << 48) >> 48;      // the low 16 bits, with their sign
c[0] += lane;
s = (s - lane) >> 16;             // remove it and shift the next lane down
// ... three more times
```

A full row of 1,024 products could reach 65,536 and overflow a lane. So the kernel works through `k` in **chunks** of 256. After each chunk it unpacks its sums, adds them into C, and starts again from zero. Unpacking 64 outputs every 256 steps costs little next to the 256 steps themselves.

The kernel is level 3's, with packed integers instead of doubles: a 4 × 4 block of packed sums, which is **4 rows × 16 columns** of C. Each step does 16 integer multiply-adds, which is 64 real ones. Everything else carries over from level 3: packed strips of B (now 4 integers per row instead of 16 doubles), packed rows of A, and pointers.

### It has to check its assumptions

The trick is exact only while the inputs really are small whole numbers. So `Multiply` checks them:

- **A:** one pass finds the largest value (8) and confirms every value is whole. From that it picks the longest power-of-two chunk where a lane can't overflow even if B's values are as large as A's. Here that's 256. Then it works out how large B's values may be: 15 here, against an actual maximum of 8.
- **B:** while packing, each value is checked as it goes into its lane, with plain arithmetic and no `if`, so the CPU never has to guess a branch:
  - `(v + maxB) | (maxB - v)` turns negative if `v` is out of range.
  - `(x - v)²` adds up to more than zero if any value had a fraction.
  - Folding the check into the packing loop means B is read once, not twice. That matters most in the browser, where every instruction counts.

If anything fails, it falls back to plain level 2 code. A kernel that silently returns wrong numbers for unexpected input is a bug waiting to happen.

### The result

| Level | Time at 32 tokens | Per multiply-add | Main limit |
|---|---|---|---|
| 1: `[,]`, i-j-k | ~260–290 ms | 2 ns | cache misses on B's column, `[,]` indexing |
| 2: i-k-j over row spans | ~32–37 ms | 0.26 ns | a load and a store for every multiply-add |
| 3: 4 × 4 register block | ~20–22 ms | 0.16 ns | one multiply per output |
| 4: four lanes per integer | ~12–14 ms | 0.10 ns | integer multiply throughput |

The same 134 million multiply-adds and exactly the same answer, about **18–22× faster** than level 1 natively.

### This is what quantized inference does

Real quantized models store weights as 8-bit or 4-bit integers, not doubles. That uses 8–16× less memory. It also lets the hardware fit more multiply-adds into each instruction, either with dedicated int8 dot-product instructions or with lane-packing tricks like this one. llama.cpp, ONNX Runtime and PyTorch's quantized kernels are built on that idea. The cost is precision: quantizing a model changes its outputs a little, and someone has to check that the model still works well enough.

### Call a library instead

These kernels are sketches. Real BLAS and quantized-GEMM kernels (OpenBLAS, MKL, BLIS, oneDNN) are written per CPU family, with tile sizes tuned to each cache level. They also use the CPU's SIMD instructions, which do 4–16 multiply-adds per instruction, and they use all cores. SIMD through System.Numerics vectors is the next native step here. This lesson leaves it out because the browser's WebAssembly runtime runs that code slower than plain scalar code, not faster.

So the practical lesson is not "write your own matrix multiply". It's: **know that loop order, register reuse and data width can cost you 10–40×**, recognize them in your own loops, and when it's really a matrix multiply, hand it to a library.
