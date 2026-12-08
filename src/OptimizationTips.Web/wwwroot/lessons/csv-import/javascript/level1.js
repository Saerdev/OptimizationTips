function importPayments(csv) {
  // Split the export into lines and drop the empty one after the last '\n'.
  // The first line is the header: orderId,customerId,currency,amount,status
  const [header, ...lines] = csv.split('\n').filter((line) => line !== '');
  const columns = header.split(',');

  // Turn every line into an object keyed by the header, so the code below can use names
  // instead of positions, and keeps working if the export adds or reorders columns.
  const rows = lines.map((line) => {
    const values = line.split(',');
    return Object.fromEntries(columns.map((name, i) => [name, values[i]]));
  });

  const payments = rows.map((row) => ({
    orderId: Number(row.orderId),
    customerId: row.customerId,
    currency: row.currency,
    amountCents: Math.round(parseFloat(row.amount) * 100), // whole cents: never add up money as floats
    status: row.status,
  }));

  const byCurrency = Map.groupBy(payments.filter((p) => p.status === 'settled'), (p) => p.currency);

  const settled = [...byCurrency].map(([currency, list]) => ({
    currency,
    payments: list.length,
    amountCents: list.reduce((sum, p) => sum + p.amountCents, 0),
  }));
  return { rows: payments.length, settled };
}
