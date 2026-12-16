// Types of the accounts REST API, generated from contracts/openapi/accounts.json (`task gen`).
// Give generated schemas short names here instead of spelling out components['schemas'][...].
import type { components, operations } from '@/gen/accounts'

/** One player's public profile, as returned by GET /profiles?ids= (records in Accounts.Client). */
export type ProfileSummary = components['schemas']['ProfileSummary']

/** Query parameters of GET /profiles. */
export type GetProfilesQuery = operations['GetProfiles']['parameters']['query']

/** Builds the GET /profiles URL for a batch of uids (`?ids=a&ids=b`). */
export function profilesUrl(baseUrl: string, query: GetProfilesQuery): string {
  const params = new URLSearchParams(query.ids.map((id) => ['ids', id]))
  return `${baseUrl}/profiles?${params}`
}

/** Name to show for a profile, falling back to the uid when the display name is empty. */
export function profileLabel(profile: ProfileSummary): string {
  return profile.displayName.trim() || profile.uid
}
