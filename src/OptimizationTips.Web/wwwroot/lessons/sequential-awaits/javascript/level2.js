async function loadProfiles(userIds, api) {
  // Calling an async function starts it immediately and returns a promise.
  // map() starts every request; Promise.all waits for all of them together.
  const promises = userIds.map((id) => api.getUser(id));

  // The results come back in the same order as the promises, not in finishing order.
  return await Promise.all(promises);
}
