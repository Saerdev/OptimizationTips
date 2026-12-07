async function loadProfiles(userIds, api) {
  // Ask for each user once, no matter how many times they appear.
  // A Set keeps the first occurrence of each value, in insertion order.
  const uniqueIds = [...new Set(userIds)];

  const fetched = await Promise.all(uniqueIds.map((id) => api.getUser(id)));

  // Index the answers by id, then rebuild the list in the caller's original order,
  // duplicates included.
  const byId = new Map(fetched.map((profile) => [profile.id, profile]));
  return userIds.map((id) => byId.get(id));
}
