async function loadProfiles(userIds, api) {
  const profiles = [];

  for (const id of userIds) {
    // Nothing is blocked while we wait, but the *loop* still waits for each response
    // before it even sends the next request.
    const profile = await api.getUser(id);
    profiles.push(profile);
  }

  return profiles;
}
