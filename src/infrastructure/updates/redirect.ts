import { net } from 'electron';

// O GitHub responde com um endereço temporário em outro servidor, que não deve receber o código de acesso.
export function resolveRedirect(url: string, headers: Record<string, string>, signal: AbortSignal) {
  return new Promise<string>((done, fail) => {
    const request = net.request({ url, redirect: 'manual', headers });
    const cancel = () => {
      request.abort();
      fail(new Error('A solicitação foi cancelada.'));
    };
    signal.addEventListener('abort', cancel, { once: true });
    const finish = () => signal.removeEventListener('abort', cancel);
    request.on('redirect', (_status, _method, location) => {
      finish();
      done(location);
      request.abort();
    });
    request.on('response', response => {
      finish();
      fail(new Error('O GitHub respondeu com o código ' + response.statusCode + '.'));
      request.abort();
    });
    request.on('error', error => {
      finish();
      fail(error);
    });
    request.end();
  });
}
