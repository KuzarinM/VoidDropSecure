// Страница «Request» — шлюз: создание сессии (режим получателя) и обратная загрузка (режим отправителя).
(function () {
    'use strict';

    // Активная вкладка ('file' | 'text' | 'image') — читается ui-utils.js
    window.currentMode = 'file';
    let privateKeyObj = null;

    const { CHUNK_SIZE, DEFAULT_PBKDF2_ITERATIONS, toBase64, fromBase64, deriveIv, deriveKeyFromPassword } = CryptoUtils;

    // switchTab из ui-utils не знает про currentMode — оборачиваем его
    const baseSwitchTab = window.switchTab;
    window.switchTab = function (mode) {
        window.currentMode = mode;
        baseSwitchTab(mode);
    };

    // === ЛОГИКА ПОЛУЧАТЕЛЯ (СОЗДАНИЕ ШЛЮЗА) ===
    async function executeActualCreate(captchaToken) {
        const btn = document.getElementById('btnCreate');
        btn.disabled = true;
        btn.innerHTML = '<span class="animate-spin inline-block mr-2">/</span> ГЕНЕРАЦИЯ КЛЮЧЕЙ...';
        try {
            const keyPair = await window.crypto.subtle.generateKey(
                { name: 'RSA-OAEP', modulusLength: 2048, publicExponent: new Uint8Array([1, 0, 1]), hash: 'SHA-256' },
                false, ['encrypt', 'decrypt']
            );
            privateKeyObj = keyPair.privateKey;
            const pubJwk = await window.crypto.subtle.exportKey('jwk', keyPair.publicKey);

            const resp = await fetch('?handler=CreateSession', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    publicKey: JSON.stringify(pubJwk),
                    captchaToken: captchaToken
                })
            });

            if (!resp.ok) throw new Error('Ошибка безопасности');

            const { id, creatorToken } = await resp.json();
            document.getElementById('creator-step-1').classList.add('hidden');
            document.getElementById('creator-step-2').classList.remove('hidden');
            const link = `${window.location.origin}/request/${id}`;
            document.getElementById('requestLink').value = link;

            new QRCode(document.getElementById('qrcode'), {
                text: link, width: 160, height: 160,
                colorDark: '#000000', colorLight: '#ffffff', correctLevel: QRCode.CorrectLevel.M
            });

            pollStatus(id, creatorToken);
        } catch (e) {
            alert('Ошибка: ' + e.message);
            btn.disabled = false;
            btn.innerHTML = 'СОЗДАТЬ ШЛЮЗ';
        }
    }

    async function createRequest() {
        showCaptcha(executeActualCreate);
    }

    async function pollStatus(sessionId, creatorToken) {
        const interval = setInterval(async () => {
            try {
                const resp = await fetch(`?handler=Check&id=${encodeURIComponent(sessionId)}`, {
                    headers: { 'X-Creator-Token': creatorToken },
                    cache: 'no-store'
                });
                if (resp.status === 200) { clearInterval(interval); const data = await resp.json(); finishReceive(data); }
                else if (resp.status === 404) { clearInterval(interval); alert('СЕССИЯ ИСТЕКЛА'); location.reload(); }
            } catch (e) { console.error(e); }
        }, 2000);
    }

    async function finishReceive(data) {
        document.getElementById('creator-step-2').innerHTML =
            `<h3 class="mt-5 text-emerald-500 font-mono text-sm animate-pulse">ДЕШИФРОВКА КАНАЛА...</h3>`;
        try {
            const encKeyBytes = fromBase64(data.encryptedKey);
            const rawOuterKey = await window.crypto.subtle.decrypt(
                { name: 'RSA-OAEP' }, privateKeyObj, encKeyBytes
            );
            const outerKeyObj = await window.crypto.subtle.exportKey('jwk',
                await window.crypto.subtle.importKey('raw', rawOuterKey, 'AES-GCM', true, ['encrypt', 'decrypt'])
            );
            window.location.href = `/view/${data.fileId}#${outerKeyObj.k}`;
        } catch (e) {
            alert('Ошибка криптографии: ' + e.message);
            location.reload();
        }
    }
    // === ЛОГИКА ОТПРАВИТЕЛЯ (ОБРАТНАЯ ЗАГРУЗКА ЧЕРЕЗ ШЛЮЗ) ===
    async function startReverseUpload() {
        if (window.currentMode === 'file' && !document.getElementById('fileInput').files[0]) { alert('Выберите файл'); return; }
        if (window.currentMode === 'image' && !SecretImage.blob) { alert('Нет картинки'); return; }
        if (window.currentMode === 'text' && !document.getElementById('textInput').value) { alert('Введите текст'); return; }
        const usePass = document.getElementById('usePassword').checked;
        if (usePass && !document.getElementById('senderPassword').value) { alert('Введите пароль'); return; }

        showCaptcha(executeActualReverseUpload);
    }

    async function executeActualReverseUpload(captchaToken) {
        const btn = document.getElementById('btnSend');
        const progressBar = document.getElementById('progressBar');
        const progressArea = document.getElementById('progressArea');

        let blobToSend = null;
        let filename = 'secret';
        let type = 'file';

        if (window.currentMode === 'file') {
            blobToSend = document.getElementById('fileInput').files[0];
            filename = blobToSend.name;
        } else if (window.currentMode === 'image') {
            blobToSend = SecretImage.blob;
            filename = 'image.png';
            type = 'image';
        } else {
            const txt = document.getElementById('textInput').value;
            blobToSend = new Blob([txt], { type: 'text/plain' });
            filename = 'message.txt';
            type = 'message';
        }
        btn.disabled = true;
        btn.innerHTML = '<span class="animate-spin inline-block mr-2">/</span> ШИФРОВАНИЕ...';
        progressArea.classList.remove('hidden');

        try {
            const fileKey = await window.crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, true, ['encrypt', 'decrypt']);
            const fileIvBase = window.crypto.getRandomValues(new Uint8Array(12));
            const password = document.getElementById('senderPassword').value;
            const usePass = document.getElementById('usePassword').checked;

            let serverWrappedKey = null;
            let passwordSalt = null;
            let keyToTransport = null;

            if (usePass) {
                const outerKey = await window.crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, true, ['encrypt', 'decrypt']);
                const salt = window.crypto.getRandomValues(new Uint8Array(16));
                passwordSalt = toBase64(salt);
                const passKey = await deriveKeyFromPassword(password, salt, DEFAULT_PBKDF2_ITERATIONS);
                const rawFileKey = await window.crypto.subtle.exportKey('raw', fileKey);
                const innerIv = window.crypto.getRandomValues(new Uint8Array(12));
                const innerEnc = await window.crypto.subtle.encrypt({ name: 'AES-GCM', iv: innerIv }, passKey, rawFileKey);
                const innerBlob = new Uint8Array(innerIv.length + innerEnc.byteLength);
                innerBlob.set(innerIv); innerBlob.set(new Uint8Array(innerEnc), 12);
                const outerIv = window.crypto.getRandomValues(new Uint8Array(12));
                const outerEnc = await window.crypto.subtle.encrypt({ name: 'AES-GCM', iv: outerIv }, outerKey, innerBlob);
                const fullBlob = new Uint8Array(outerIv.length + outerEnc.byteLength);
                fullBlob.set(outerIv); fullBlob.set(new Uint8Array(outerEnc), 12);
                serverWrappedKey = toBase64(fullBlob);
                keyToTransport = await window.crypto.subtle.exportKey('raw', outerKey);
            } else {
                keyToTransport = await window.crypto.subtle.exportKey('raw', fileKey);
            }

            const metaObj = { filename, size: blobToSend.size, iv: toBase64(fileIvBase), type };
            if (usePass) {
                metaObj.kdfIterations = DEFAULT_PBKDF2_ITERATIONS;
            }
            const metaDataString = JSON.stringify(metaObj);

            const initResp = await fetch('/?handler=Init', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    meta: metaDataString,
                    ttl: 60,
                    limit: 1,
                    passwordSalt: passwordSalt,
                    wrappedKey: serverWrappedKey,
                    captchaToken: captchaToken
                })
            });
            if (!initResp.ok) throw new Error('Запрос отклонен узлом');
            const { id: fileId } = await initResp.json();

            let offset = 0;
            let chunkIndex = 0;
            while (offset < blobToSend.size) {
                const chunkBlob = blobToSend.slice(offset, offset + CHUNK_SIZE);
                const chunkBuffer = await chunkBlob.arrayBuffer();
                const chunkIv = deriveIv(fileIvBase, chunkIndex);
                const encryptedChunk = await window.crypto.subtle.encrypt({ name: 'AES-GCM', iv: chunkIv }, fileKey, chunkBuffer);
                const chunkResp = await fetch(`/?handler=Chunk&id=${encodeURIComponent(fileId)}`, { method: 'POST', body: encryptedChunk });
                if (!chunkResp.ok) throw new Error('ОШИБКА ЗАГРУЗКИ ЧАСТИ');
                offset += CHUNK_SIZE; chunkIndex++;
                const p = Math.min(100, Math.round((offset / blobToSend.size) * 100));
                progressBar.style.width = p + '%'; document.getElementById('progressText').innerText = p + '%';
            }

            const finalizeResp = await fetch(`/?handler=Finalize&id=${encodeURIComponent(fileId)}`, { method: 'POST' });
            if (!finalizeResp.ok) throw new Error('ОШИБКА ФИНАЛИЗАЦИИ ЗАГРУЗКИ');

            const receiverPubJson = document.getElementById('receiverPub').value;
            const rsaPubKey = await window.crypto.subtle.importKey('jwk', JSON.parse(receiverPubJson), { name: 'RSA-OAEP', hash: 'SHA-256' }, false, ['encrypt']);
            const encryptedTransportKey = await window.crypto.subtle.encrypt({ name: 'RSA-OAEP' }, rsaPubKey, keyToTransport);

            const sessionId = document.getElementById('sessionId').value;
            const completeResp = await fetch('?handler=CompleteSession', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    sessionId: sessionId,
                    fileId: fileId,
                    encryptedKey: toBase64(new Uint8Array(encryptedTransportKey)),
                    metaJson: metaDataString
                })
            });
            if (!completeResp.ok) throw new Error('ОШИБКА ЗАВЕРШЕНИЯ СЕССИИ');

            document.getElementById('sender-ui').classList.add('hidden');
            document.getElementById('sender-success').classList.remove('hidden');

        } catch (e) {
            console.error(e);
            alert('Error: ' + e.message);
            btn.disabled = false;
        }
    }

    // === УТИЛИТЫ СТРАНИЦЫ ===
    function copyLink() {
        const copyText = document.getElementById('requestLink');
        copyText.select();
        navigator.clipboard.writeText(copyText.value);
    }

    function downloadQrImage() {
        const c = document.getElementById('qrcode').querySelector('canvas');
        if (c) {
            const a = document.createElement('a');
            a.href = c.toDataURL('image/png');
            a.download = 'void-drop-qr.png';
            a.click();
        }
    }

    // Экспорт функций для inline-обработчиков в разметке
    window.createRequest = createRequest;
    window.copyLink = copyLink;
    window.downloadQrImage = downloadQrImage;
    window.startReverseUpload = startReverseUpload;

    // Инициализация страницы
    document.addEventListener('DOMContentLoaded', function () {
        initImagePaste();
    });
})();