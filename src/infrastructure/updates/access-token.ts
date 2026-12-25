import { mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import { dirname } from 'node:path';

export interface Encryption {
  isAsyncEncryptionAvailable(): Promise<boolean>;
  encryptStringAsync(value: string): Promise<Buffer>;
  decryptStringAsync(value: Buffer): Promise<{ result: string }>;
}

// O código fica cifrado para o usuário do Windows e nunca é enviado de volta à interface.
export async function createAccessToken(file: string, encryption: Encryption) {
  let value: string | null = null;
  try {
    value = (await encryption.decryptStringAsync(await readFile(file))).result;
  } catch {
    // A missing or unreadable file only means that the code has to be entered again.
  }
  return {
    get: () => value,
    async set(input: unknown) {
      const token = typeof input === 'string' ? input.trim() : '';
      if (!/^[A-Za-z0-9_]{20,255}$/.test(token)) throw new Error('O código de acesso do GitHub tem um formato inválido.');
      if (!await encryption.isAsyncEncryptionAvailable()) throw new Error('O Windows não permitiu guardar o código com segurança.');
      await mkdir(dirname(file), { recursive: true });
      await writeFile(file, await encryption.encryptStringAsync(token));
      value = token;
    },
    async clear() {
      await rm(file, { force: true });
      value = null;
    },
  };
}
