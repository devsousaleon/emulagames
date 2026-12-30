import assert from 'node:assert/strict';
import test from 'node:test';
import { recommendedQuality } from '../src/domain/settings';

test('a qualidade recomendada preenche a altura da tela', () => {
  const resolutions = [768, 1080, 1440, 2160].map(height => [recommendedQuality('ps2', height).resolution, recommendedQuality('ps3', height).resolution]);
  assert.deepEqual(resolutions, [[200, 150], [300, 150], [400, 200], [400, 200]]);
  assert.deepEqual(recommendedQuality('ps2', 1080), { resolution: 300, textureFilter: 16, sharpen: true });
  assert.equal('textureFilter' in recommendedQuality('ps3', 1080), false);
});
