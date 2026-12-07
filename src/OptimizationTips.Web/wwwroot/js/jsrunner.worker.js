// Runs user JavaScript off the UI thread. A fresh worker is created per run, so state never
// leaks between runs and an infinite loop can be stopped by terminating the worker.

const OUTPUT_LIMIT = 20_000;
const AsyncFunction = (async () => {}).constructor;
let output = "";
let truncated = false;

function format(value) {
  if (typeof value === "string") return value;
  try {
    return JSON.stringify(value, (k, v) => (v instanceof Map ? Object.fromEntries(v) : v instanceof Set ? [...v] : v));
  } catch {
    return String(value);
  }
}

function capture(...args) {
  if (truncated) return;
  const line = args.map(format).join(" ") + "\n";
  if (output.length + line.length > OUTPUT_LIMIT) {
    output += line.slice(0, OUTPUT_LIMIT - output.length);
    truncated = true;
  } else {
    output += line;
  }
}

for (const name of ["log", "info", "warn", "error", "debug"]) console[name] = capture;

function takeOutput() {
  const text = truncated ? output + `\n… output truncated after ${OUTPUT_LIMIT.toLocaleString()} characters` : output;
  output = "";
  truncated = false;
  return text;
}

// The body of `new Function` starts after the generated header plus our "use strict" line.
const HEADER_LINES = 3;

function formatError(err, codeLines) {
  const name = err?.name ?? "Error";
  const message = err?.message ?? String(err);
  let where = "";
  const m = /<anonymous>:(\d+):(\d+)/.exec(err?.stack ?? "");
  if (m) {
    const line = Number(m[1]) - HEADER_LINES;
    if (line >= 1 && line <= codeLines) where = ` (your code, line ${line})`;
    else if (line > codeLines) where = ` (harness, line ${line - codeLines - 1})`;
  }
  return { message: `${name}: ${message}${where}`, line: m ? Number(m[1]) - HEADER_LINES : 0 };
}

const isPromise = (v) => v !== null && typeof v === "object" && typeof v.then === "function";

async function benchmark(req) {
  const codeLines = req.code.split("\n").length;
  let program;
  try {
    program = new Function(
      `"use strict";\n${req.code}\n${req.harness}\n` +
        `return { setup, execute, describe, mutatesInput: typeof mutatesInput !== "undefined" && mutatesInput };`
    )();
  } catch (err) {
    return { ok: false, error: formatError(err, codeLines).message, errorLine: 0, output: takeOutput() };
  }

  try {
    const run = (input) => {
      const r = program.execute(input);
      return isPromise(r) ? r : null;
    };
    let input = program.setup(req.size);
    let start = performance.now();
    let result = program.execute(input);
    if (isPromise(result)) result = await result;
    const firstMs = performance.now() - start;
    const description = String(program.describe(result));
    const consoleOutput = takeOutput();
    console.log = console.info = console.warn = console.error = console.debug = () => {};

    const samples = [];
    let iterations = 1;
    if (req.singleRun || firstMs >= req.budgetMs) {
      samples.push(firstMs);
    } else {
      let perIteration = Math.max(firstMs, 0.0005);
      const total = performance.now();
      while (samples.length < req.maxSamples &&
             (performance.now() - total < req.budgetMs || samples.length < req.minSamples)) {
        const batch = Math.min(1_000_000, Math.max(1, Math.ceil(req.targetSampleMs / perIteration)));
        const inputs = program.mutatesInput ? Array.from({ length: batch }, () => program.setup(req.size)) : null;
        start = performance.now();
        for (let i = 0; i < batch; i++) {
          const pending = run(inputs ? inputs[i] : input);
          if (pending) await pending;
        }
        perIteration = Math.max((performance.now() - start) / batch, 0.0005);
        samples.push(perIteration);
        iterations += batch;
      }
    }
    samples.sort((a, b) => a - b);
    return {
      ok: true,
      medianMs: samples[Math.floor(samples.length / 2)],
      minMs: samples[0],
      firstRunMs: firstMs,
      samples: samples.length,
      iterations,
      description,
      output: consoleOutput,
    };
  } catch (err) {
    const e = formatError(err, codeLines);
    return { ok: false, error: e.message, errorLine: e.line, output: takeOutput() };
  }
}

async function runProgram(req) {
  const codeLines = req.code.split("\n").length;
  const start = performance.now();
  try {
    const fn = new AsyncFunction(`"use strict";\n${req.code}`);
    await fn();
    return { ok: true, output: takeOutput(), elapsedMs: performance.now() - start };
  } catch (err) {
    const e = formatError(err, codeLines);
    return { ok: false, error: e.message, errorLine: e.line, output: takeOutput(), elapsedMs: performance.now() - start };
  }
}

self.onmessage = async (event) => {
  const req = event.data;
  const result = req.kind === "program" ? await runProgram(req) : await benchmark(req);
  self.postMessage(result);
};
