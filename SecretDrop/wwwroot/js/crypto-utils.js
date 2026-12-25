// Криптографические утилиты (Web Crypto API), общие для страниц Index, Request и View.
window.CryptoUtils = (function () {
    'use strict';

    const CHUNK_SIZE = 4 * 1024 * 1024; // 4 МБ на чанк
    const DEFAULT_PBKDF2_ITERATIONS = 600000;
    const LEGACY_PBKDF2_ITERATIONS = 100000;

    function toBase64(u8) {
        return btoa(String.fromCharCode.apply(null, u8));
    }

    function fromBase64(str) {
        return Uint8Array.from(atob(str), c => c.charCodeAt(0));
    }

    // Детерминированный IV для чанка: базовый IV с XOR-ом счётчика чанка в последние 4 байта
    function deriveIv(baseIv, counter) {
        const iv = new Uint8Array(baseIv);
        const view = new DataView(iv.buffer);
        const currentLast4 = view.getUint32(8, true);
        view.setUint32(8, currentLast4 ^ counter, true);
        return iv;
    }

    // Вывод ключа AES-GCM из пароля через PBKDF2 (по умолчанию 600k итераций, SHA-256)
    async function deriveKeyFromPassword(password, salt, iterations = DEFAULT_PBKDF2_ITERATIONS) {
        const enc = new TextEncoder();
        const keyMaterial = await window.crypto.subtle.importKey('raw', enc.encode(password), { name: 'PBKDF2' }, false, ['deriveKey']);
        return await window.crypto.subtle.deriveKey(
            { name: 'PBKDF2', salt: salt, iterations: iterations, hash: 'SHA-256' },
            keyMaterial,
            { name: 'AES-GCM', length: 256 },
            false,
            ['encrypt', 'decrypt']
        );
    }

    return {
        CHUNK_SIZE,
        DEFAULT_PBKDF2_ITERATIONS,
        LEGACY_PBKDF2_ITERATIONS,
        toBase64,
        fromBase64,
        deriveIv,
        deriveKeyFromPassword
    };
})();