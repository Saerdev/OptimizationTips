function rollingAverage(samples, windowMs) {
  const averages = new Array(samples.length);

  for (let i = 0; i < samples.length; i++) {
    const start = samples[i].timestampMs - windowMs;

    // The samples are in time order, so the window is the run of samples just before
    // this one. Walk backwards and stop at the first sample that's too old.
    let sum = 0;
    let j = i;
    while (j >= 0 && samples[j].timestampMs > start) {
      sum += samples[j].latencyMs;
      j--;
    }

    const count = i - j;
    averages[i] = sum / count;
  }

  return averages;
}
