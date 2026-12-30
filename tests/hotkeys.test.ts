import assert from 'node:assert/strict';
import { test } from 'node:test';
import { defaultHotkeys, withHotkey } from '../src/domain/settings';

test('uma tecla escolhida para outra ação deixa a anterior sem tecla', () => {
  const changed = withHotkey(defaultHotkeys, 'restart', 'F2');
  assert.equal(changed.restart, 'F2');
  assert.equal(changed.saveState, null);
  assert.equal(changed.loadState, 'F4');
  assert.equal(withHotkey(changed, 'pause', null).pause, null);
});
