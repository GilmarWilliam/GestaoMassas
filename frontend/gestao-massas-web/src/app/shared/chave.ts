/**
 * Identifica um envio, para que repeti-lo não repita a operação. Gere uma ao abrir o formulário.
 * Não usa crypto.randomUUID porque ele não existe em endereços sem HTTPS, como http://192.168.0.10.
 */
export function novaChave(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;

  return [...bytes]
    .map((byte) => byte.toString(16).padStart(2, '0'))
    .join('')
    .replace(/^(.{8})(.{4})(.{4})(.{4})/, '$1-$2-$3-$4-');
}
