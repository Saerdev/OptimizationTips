function rollingAverage(samples, windowMs) {
  return samples.map((sample) => {
    const end = sample.timestampMs;
    const start = end - windowMs;

    // Every request in the 5 minutes up to and including this one...
    const inWindow = samples.filter((s) => s.timestampMs > start && s.timestampMs <= end);

    // ...and their average latency.
    return inWindow.reduce((sum, s) => sum + s.latencyMs, 0) / inWindow.length;
  });
}
