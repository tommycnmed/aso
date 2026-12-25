import { hasEnabledAssignment } from './models';

describe('hasEnabledAssignment (gán trước khi xuất bản)', () => {
  it('requires at least one enabled assignment', () => {
    expect(hasEnabledAssignment([])).toBe(false);
    expect(hasEnabledAssignment([{ enabled: false }])).toBe(false);
    expect(hasEnabledAssignment([{ enabled: false }, { enabled: true }])).toBe(true);
  });
});
