function rollingAverage(samples, windowMs) {
  const averages = new Array(samples.length);

  // The window is samples[oldest..i]. Both ends only ever move forward, so each sample
  // is added to the sum once (when it enters) and subtracted once (when it leaves).
  let sum = 0;
  let oldest = 0;

  for (let i = 0; i < samples.length; i++) {
    const start = samples[i].timestampMs - windowMs;

    // The new sample enters the window...
    sum += samples[i].latencyMs;

    // ...and anything that's now more than 5 minutes old leaves it.
    while (samples[oldest].timestampMs <= start) {
      sum -= samples[oldest].latencyMs;
      oldest++;
    }

    const count = i - oldest + 1;
    averages[i] = sum / count;
  }

  return averages;
}
