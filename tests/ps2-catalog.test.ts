import assert from 'node:assert/strict';
import { writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { test } from 'node:test';
import type { TestContext } from 'node:test';
import { scanGames } from '../src/infrastructure/games/consoles/catalog';
import { makeState, temporaryDirectory } from './helpers';

async function scan(context: TestContext, files: Record<string, string>) {
  const directory = await temporaryDirectory(context);
  await Promise.all(Object.entries(files).map(([name, contents]) => writeFile(join(directory, name), contents)));
  const { settings } = makeState();
  settings.gameDirectories.ps2 = [directory];
  return (await scanGames(settings, 'ps2')).map(game => game.name + '.' + game.format).sort();
}

test('cue e bin aparecem como um jogo que o PCSX2 abre', async context => {
  assert.deepEqual(await scan(context, {
    'Jogo.cue': 'FILE "Jogo.bin" BINARY\r\n  TRACK 01 MODE2/2352\r\n    INDEX 01 00:00:00\r\n', 'Jogo.bin': '',
  }), ['Jogo.BIN']);
});

test('faixas de áudio separadas não viram jogos', async context => {
  assert.deepEqual(await scan(context, {
    'Jogo.cue': 'FILE "Jogo (Track 1).bin" BINARY\n  TRACK 01 MODE2/2352\nFILE "Jogo (Track 2).bin" BINARY\n  TRACK 02 AUDIO\n',
    'Jogo (Track 1).bin': '', 'Jogo (Track 2).bin': '',
  }), ['Jogo (Track 1).BIN']);
});

test('cue sem imagem ou ilegível não cria nem esconde jogos', async context => {
  assert.deepEqual(await scan(context, { 'Sozinho.cue': '', 'Outro.cue': 'texto', 'Outro.bin': '', 'Disco.iso': '' }),
    ['Disco.ISO', 'Outro.BIN']);
});
