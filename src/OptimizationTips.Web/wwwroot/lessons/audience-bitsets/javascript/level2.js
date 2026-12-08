function countAudiences(data) {
  // Build every segment's Set once, and share them between all the campaigns.
  const members = data.segments.map(segment => new Set(segment.userIds));

  return data.campaigns.map(campaign => {
    // Smallest segment first: the audience can't be bigger than that, so it's all we walk.
    const sets = campaign.segmentIndexes
      .map(index => members[index])
      .sort((a, b) => a.size - b.size);

    let count = 0;
    for (const userId of sets[0]) {
      let inAll = true;
      for (let k = 1; k < sets.length; k++) {
        if (!sets[k].has(userId)) {
          inAll = false;
          break;
        }
      }
      if (inAll) count++;
    }
    return count;
  });
}
