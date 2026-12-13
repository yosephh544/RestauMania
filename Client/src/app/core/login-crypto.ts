import { p256 } from '@noble/curves/nist.js';
import { gcm } from '@noble/ciphers/aes.js';
import { hkdf } from '@noble/hashes/hkdf.js';
import { sha256 } from '@noble/hashes/sha2.js';
import { randomBytes } from '@noble/hashes/utils.js';

/**
 * Encrypted sign-in (matches the API's LoginEnvelopeService).
 *
 * The browser makes a throwaway P-256 key, agrees a shared secret with the server's public
 * key (ECDH), derives an AES-256-GCM key with HKDF-SHA256 using the server's one-time
 * challenge as salt, and encrypts the same JSON body the plain endpoint would take.
 * The server still receives the real password and checks it with bcrypt, so nothing
 * password-equivalent is ever sent readable, and each challenge only works once.
 *
 * Pure-JS libraries are used because browsers disable WebCrypto (crypto.subtle) on plain
 * HTTP pages; crypto.getRandomValues, which these use for randomness, stays available.
 */

export const LOGIN_ALGORITHM = 'ECDH-P256+HKDF-SHA256+A256GCM';
const VERSION = 'rms-login-v1';

export type LoginKind = 'password' | 'pin';

export interface LoginKey {
  algorithm: string;
  keyId: string;
  publicKey: string;
  challenge: string;
  expiresAt: string;
}

export interface EncryptedLogin {
  kind: LoginKind;
  keyId: string;
  challenge: string;
  clientPublicKey: string;
  iv: string;
  ciphertext: string;
}

export function encryptLogin(kind: LoginKind, key: LoginKey, credentials: object): EncryptedLogin {
  if (key.algorithm !== LOGIN_ALGORITHM) throw new Error('Unsupported sign-in key.');

  const serverPublic = fromBase64(key.publicKey);
  const salt = fromBase64(key.challenge);
  const clientSecret = p256.utils.randomSecretKey();
  const clientPublic = p256.getPublicKey(clientSecret, false);
  // Compressed shared point: drop the prefix byte to get the raw X coordinate (the ECDH secret).
  const sharedPoint = p256.getSharedSecret(clientSecret, serverPublic, true);
  const shared = sharedPoint.slice(1);
  const aesKey = hkdf(sha256, shared, salt, utf8(VERSION), 32);
  const iv = randomBytes(12);
  const aad = utf8(`${VERSION}|${kind}|${key.keyId}|${key.challenge}`);
  const plaintext = utf8(JSON.stringify(credentials));
  const ciphertext = gcm(aesKey, iv, aad).encrypt(plaintext);

  for (const secret of [clientSecret, sharedPoint, shared, aesKey, plaintext]) secret.fill(0);

  return {
    kind,
    keyId: key.keyId,
    challenge: key.challenge,
    clientPublicKey: toBase64(clientPublic),
    iv: toBase64(iv),
    ciphertext: toBase64(ciphertext),
  };
}

function utf8(value: string): Uint8Array {
  return new TextEncoder().encode(value);
}

function fromBase64(value: string): Uint8Array {
  return Uint8Array.from(atob(value), (character) => character.charCodeAt(0));
}

function toBase64(bytes: Uint8Array): string {
  let binary = '';
  for (const byte of bytes) binary += String.fromCharCode(byte);
  return btoa(binary);
}
