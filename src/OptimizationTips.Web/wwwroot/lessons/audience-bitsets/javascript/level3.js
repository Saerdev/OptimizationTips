function countAudiences(data) {
  // User ids run 1..userCount, so an id can be an array index:
  // isMember[s][userId] is 1 when that user is in segment s.
  const isMember = data.segments.map(segment => {
    const flags = new Uint8Array(data.userCount + 1);
    for (const userId of segment.userIds) flags[userId] = 1;
    return flags;
  });

  return data.campaigns.map(campaign => {
    // Still walk the smallest segment, but each check is now an array read, not a hash lookup.
    const segmentIndexes = campaign.segmentIndexes
      .slice() // sort() works in place: don't reorder the caller's array
      .sort((a, b) => data.segments[a].userIds.length - data.segments[b].userIds.length);
    const smallest = data.segments[segmentIndexes[0]].userIds;

    let count = 0;
    for (let i = 0; i < smallest.length; i++) {
      const userId = smallest[i];
      let inAll = true;
      for (let k = 1; k < segmentIndexes.length; k++) {
        if (isMember[segmentIndexes[k]][userId] === 0) {
          inAll = false;
          break;
        }
      }
      if (inAll) count++;
    }
    return count;
  });
}
