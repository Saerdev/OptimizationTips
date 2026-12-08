function countAudiences(data) {
  return data.campaigns.map(campaign => {
    const [first, ...rest] = campaign.segmentIndexes;

    // Start with the first segment and keep only the users who are also in each of the others.
    let audience = data.segments[first].userIds;
    for (const index of rest) {
      const other = new Set(data.segments[index].userIds);
      audience = audience.filter(userId => other.has(userId));
    }

    return audience.length;
  });
}
