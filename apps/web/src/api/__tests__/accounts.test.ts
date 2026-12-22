import { describe, expect, it } from 'vitest'
import { type ProfileSummary, profileLabel, profilesUrl } from '../accounts'

describe('accounts API helpers', () => {
  it('should repeat ids in the profiles query', () => {
    expect(profilesUrl('http://x', { ids: ['a', 'b c'] })).toBe('http://x/profiles?ids=a&ids=b+c')
  })

  it('should label a profile by display name, or uid when blank', () => {
    const profile: ProfileSummary = { uid: 'u1', displayName: 'Ada', avatarUrl: null }
    expect(profileLabel(profile)).toBe('Ada')
    expect(profileLabel({ ...profile, displayName: ' ' })).toBe('u1')
  })
})
