function countAudiences(data) {
  // User ids run 1..userCount, so user N can simply be bit N: one 32-bit word holds 32 users.
  // (JavaScript's bitwise operators work on 32 bits, so Uint32Array is the natural word size.)
  const wordCount = (data.userCount >>> 5) + 1;

  // One bitset per segment, built once. At 100,000 users each one is 12.5 KB.
  const bitsets = data.segments.map(segment => {
    const bits = new Uint32Array(wordCount);
    for (const userId of segment.userIds) {
      bits[userId >>> 5] |= 1 << (userId & 31);
    }
    return bits;
  });

  const audience = new Uint32Array(wordCount);
  return data.campaigns.map(campaign => {
    const segmentIndexes = campaign.segmentIndexes;

    const last = segmentIndexes.length - 1;

    // AND all but the last segment together, 32 users per operation...
    audience.set(bitsets[segmentIndexes[0]]);
    for (let k = 1; k < last; k++) {
      const bits = bitsets[segmentIndexes[k]];
      for (let w = 0; w < wordCount; w++) audience[w] &= bits[w];
    }

    // ...then AND in the last one and count the bits that survive, in the same pass.
    const lastBits = bitsets[segmentIndexes[last]];
    let count = 0;
    for (let w = 0; w < wordCount; w++) count += popCount(audience[w] & lastBits[w]);
    return count;
  });
}

// Counts the 1 bits in a 32-bit integer without looping over them: add up neighbouring bits
// in pairs, then in nibbles, then let one multiply add the four byte counts into the top byte.
function popCount(x) {
  x = x - ((x >>> 1) & 0x55555555);
  x = (x & 0x33333333) + ((x >>> 2) & 0x33333333);
  x = (x + (x >>> 4)) & 0x0f0f0f0f;
  return Math.imul(x, 0x01010101) >>> 24;
}
