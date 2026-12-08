function importPayments(csv) {
  // Running totals per currency, filled in as we go: no array of parsed rows.
  const totals = new Map(); // currency -> { currency, payments, amountCents }

  let rows = 0;
  let lineStart = csv.indexOf('\n') + 1; // skip the header

  while (lineStart < csv.length) {
    let lineEnd = csv.indexOf('\n', lineStart);
    if (lineEnd < 0) lineEnd = csv.length;
    if (lineEnd === lineStart) { lineStart++; continue; } // empty line
    rows++;

    // orderId,customerId,currency,amount,status: find the four commas instead of splitting.
    const c1 = csv.indexOf(',', lineStart);
    const c2 = csv.indexOf(',', c1 + 1);
    const c3 = csv.indexOf(',', c2 + 1);
    const c4 = csv.indexOf(',', c3 + 1);
    if (c1 < 0 || c2 < 0 || c3 < 0 || c4 < 0 || c4 >= lineEnd) {
      throw new Error(`Malformed payment row: '${csv.slice(lineStart, lineEnd)}'`);
    }

    const amountCents = Math.round(parseFloat(csv.slice(c3 + 1, c4)) * 100);

    // Compare the status where it stands: startsWith with a position creates no string.
    const isSettled = lineEnd - (c4 + 1) === 7 && csv.startsWith('settled', c4 + 1);
    if (!isSettled) {
      lineStart = lineEnd + 1;
      continue;
    }

    const currency = csv.slice(c2 + 1, c3);
    let total = totals.get(currency);
    if (total === undefined) {
      total = { currency, payments: 0, amountCents: 0 };
      totals.set(currency, total);
    }
    total.payments++;
    total.amountCents += amountCents;

    lineStart = lineEnd + 1;
  }

  return { rows, settled: [...totals.values()] };
}
