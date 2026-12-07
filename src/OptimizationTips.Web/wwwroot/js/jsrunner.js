// Main-thread side of the JavaScript runner. Each request gets its own worker, which is
// terminated when it finishes, times out, or the user presses Stop.

let current = null;

export function run(request, timeoutMs) {
  stop();
  return new Promise((resolve) => {
    const worker = new Worker(new URL("./jsrunner.worker.js", import.meta.url));
    const finish = (result) => {
      clearTimeout(timer);
      worker.terminate();
      if (current?.worker === worker) current = null;
      resolve(result);
    };
    const timer = setTimeout(
      () => finish({ ok: false, error: `Stopped after ${timeoutMs / 1000} s. Is there an infinite loop?`, output: "" }),
      timeoutMs
    );
    worker.onmessage = (e) => finish(e.data);
    worker.onerror = (e) => {
      e.preventDefault();
      finish({ ok: false, error: e.message || "The worker crashed.", output: "" });
    };
    current = { worker, finish };
    worker.postMessage(request);
  });
}

export function stop() {
  current?.finish({ ok: false, error: "Stopped.", output: "" });
}
