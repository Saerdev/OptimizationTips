// A currency code is three letters A-Z, so there are only 26 × 26 × 26 = 17,576 possible codes:
// few enough to give every one of them a slot in a typed array.
const CODE_COUNT = 26 * 26 * 26;

// Character codes we look for.
const NEWLINE = 10; // '\n'
const COMMA = 44;   // ','
const DOT = 46;     // '.'
const ZERO = 48;    // '0'
const A = 65;       // 'A'

function importPayments(csv) {
  const payments = new Int32Array(CODE_COUNT);
  const cents = new Float64Array(CODE_COUNT); // whole cents; a double holds integers exactly up to 2^53

  const n = csv.length;
  let rows = 0;
  let p = csv.indexOf('\n') + 1; // skip the header; from here on `p` only moves forward

  while (p < n) {
    if (csv.charCodeAt(p) === NEWLINE) { p++; continue; } // empty line
    const lineStart = p;
    rows++;

    // orderId,customerId: walk past two commas, but never past the end of the line.
    for (let commas = 0; commas < 2; p++) {
      const ch = csv.charCodeAt(p); // NaN past the end of the string
      if (ch === COMMA) commas++;
      else if (ch === NEWLINE || p >= n) throw badRow(csv, lineStart);
    }

    // Currency: three letters A-Z and a comma, straight into a slot number. "EUR" = (4 × 26 + 20) × 26 + 17.
    // Written as !(x >= 0 && x <= 25) so that NaN (reading past the end) is rejected too.
    const c0 = csv.charCodeAt(p) - A;
    const c1 = csv.charCodeAt(p + 1) - A;
    const c2 = csv.charCodeAt(p + 2) - A;
    if (!(c0 >= 0 && c0 <= 25) || !(c1 >= 0 && c1 <= 25) || !(c2 >= 0 && c2 <= 25) ||
        csv.charCodeAt(p + 3) !== COMMA) {
      throw badRow(csv, lineStart);
    }
    const currency = (c0 * 26 + c1) * 26 + c2;
    p += 4;

    // Amount: digits, '.', two digits, ','. Accumulate whole cents as we read: "1234.50" = 123450.
    let amount = 0;
    const digitsStart = p;
    let digit = csv.charCodeAt(p) - ZERO;
    while (digit >= 0 && digit <= 9) {
      amount = amount * 10 + digit;
      p++;
      digit = csv.charCodeAt(p) - ZERO;
    }
    const d1 = csv.charCodeAt(p + 1) - ZERO;
    const d2 = csv.charCodeAt(p + 2) - ZERO;
    if (p === digitsStart || p - digitsStart > 12 || csv.charCodeAt(p) !== DOT ||
        !(d1 >= 0 && d1 <= 9) || !(d2 >= 0 && d2 <= 9) || csv.charCodeAt(p + 3) !== COMMA) {
      throw badRow(csv, lineStart);
    }
    amount = amount * 100 + d1 * 10 + d2;
    p += 4;

    // Status: the common case is "settled\n", and then we already know where the next line starts.
    if (csv.startsWith('settled\n', p) || (p + 7 === n && csv.startsWith('settled', p))) {
      payments[currency]++;
      cents[currency] += amount;
      p += 8;
    } else {
      const end = csv.indexOf('\n', p);
      p = end < 0 ? n : end + 1;
    }
  }

  // Turn the used slots back into currency codes. These are the only strings we create.
  const settled = [];
  for (let slot = 0; slot < CODE_COUNT; slot++) {
    if (payments[slot] === 0) continue;
    const code = String.fromCharCode(A + Math.floor(slot / 676), A + (Math.floor(slot / 26) % 26), A + (slot % 26));
    settled.push({ currency: code, payments: payments[slot], amountCents: cents[slot] });
  }
  return { rows, settled };
}

// Only called when something is wrong, so it can afford to find the end of the line.
function badRow(csv, lineStart) {
  const end = csv.indexOf('\n', lineStart);
  return new Error(`Malformed payment row: '${csv.slice(lineStart, end < 0 ? csv.length : end)}'`);
}
