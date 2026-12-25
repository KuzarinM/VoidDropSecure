// Страница «View»: получение метаданных, расшифровка и отображение данных.
(function () {
    'use strict';
    if (window.streamSaver) {
        window.streamSaver.mitm = `${window.location.origin}/streamsaver/mitm.html`;
    }

    const CHUNK_SIZE = CryptoUtils.CHUNK_SIZE;
    const TAG_LENGTH = 16;
    const ENCRYPTED_CHUNK_SIZE = CHUNK_SIZE + TAG_LENGTH;

    let globalMeta = null;
    let globalId = null;

    async function processSecret() {
        const pathParts = window.location.pathname.split('/').filter(Boolean);
        globalId = pathParts[pathParts.length - 1] || '';
        const urlHash = window.location.hash.substring(1);

        if (!urlHash) {
            document.getElementById('errorArea').classList.remove('hidden');
            document.getElementById('errorText').innerText = 'КРИТИЧЕСКАЯ ОШИБКА: Ключ шифрования отсутствует в ссылке.';
            return;
        }

        const btn = document.getElementById('btnReveal');
        btn.disabled = true;
        btn.innerHTML = '<span class="animate-spin inline-block mr-2">/</span> ЗАГРУЗКА МЕТАДАННЫХ...';

        try {
            const metaResp = await fetch(`?handler=Meta&id=${globalId}`);
            if (!metaResp.ok) throw new Error(metaResp.status === 404 ? 'ФАЙЛ НЕ НАЙДЕН' : 'ОШИБКА СЕРВЕРА');
            globalMeta = await metaResp.json();

            const urlKey = await window.crypto.subtle.importKey(
                'jwk', { k: urlHash, kty: 'oct', alg: 'A256GCM', ext: true },
                { name: 'AES-GCM' }, false, ['decrypt']
            );

            if (globalMeta.hasPassword) {
                globalMeta.urlKeyObj = urlKey;
                document.getElementById('lockedState').classList.add('hidden');
                document.getElementById('passwordPrompt').classList.remove('hidden');
                document.getElementById('receiverPassword').focus();
            } else {
                await startDownload(urlKey);
            }
        } catch (err) {
            console.error(err);
            document.getElementById('lockedState').classList.add('hidden');
            document.getElementById('errorArea').classList.remove('hidden');
            document.getElementById('errorText').innerText = err.message;
        }
    }
    async function decryptWithPassword() {
        const password = document.getElementById('receiverPassword').value;
        const errorDiv = document.getElementById('passError');
        const btnPass = document.querySelector('#passwordPrompt button');

        if (!password) return;
        errorDiv.classList.add('hidden');
        btnPass.disabled = true;
        btnPass.innerHTML = '<span class="animate-spin">/</span> ОБРАБОТКА';

        try {
            const fileMeta = JSON.parse(globalMeta.metaJson);
            const iterations = Number.isInteger(fileMeta.kdfIterations)
                && fileMeta.kdfIterations >= CryptoUtils.LEGACY_PBKDF2_ITERATIONS
                && fileMeta.kdfIterations <= 5000000
                ? fileMeta.kdfIterations
                : CryptoUtils.LEGACY_PBKDF2_ITERATIONS;

            const salt = CryptoUtils.fromBase64(globalMeta.passwordSalt);
            const passKey = await CryptoUtils.deriveKeyFromPassword(password, salt, iterations);;
            const fullBlob = CryptoUtils.fromBase64(globalMeta.wrappedKey);

            const outerIv = fullBlob.slice(0, 12);
            const outerData = fullBlob.slice(12);
            const innerBlobBuffer = await window.crypto.subtle.decrypt(
                { name: 'AES-GCM', iv: outerIv }, globalMeta.urlKeyObj, outerData
            );

            const innerBlob = new Uint8Array(innerBlobBuffer);
            const innerIv = innerBlob.slice(0, 12);
            const innerData = innerBlob.slice(12);
            const rawFileKey = await window.crypto.subtle.decrypt(
                { name: 'AES-GCM', iv: innerIv }, passKey, innerData
            );

            const fileKey = await window.crypto.subtle.importKey(
                'raw', rawFileKey, 'AES-GCM', false, ['decrypt']
            );

            document.getElementById('passwordPrompt').classList.add('hidden');
            document.getElementById('lockedState').classList.remove('hidden');
            document.getElementById('status').innerText = 'ПАРОЛЬ ПРИНЯТ. ЗАПУСК ПОТОКА...';
            await startDownload(fileKey);

        } catch (e) {
            console.error(e);
            errorDiv.innerText = 'ОТКАЗАНО: НЕВЕРНЫЙ ПАРОЛЬ';
            errorDiv.classList.remove('hidden');
            btnPass.disabled = false;
            btnPass.innerHTML = '<i class="bi bi-key-fill mr-2"></i> ОТКРЫТЬ ДОСТУП';
        }
    }
    async function startDownload(fileKey) {
        try {
            const fileMeta = JSON.parse(globalMeta.metaJson);
            const fileIvBase = CryptoUtils.fromBase64(fileMeta.iv);

            const fileResp = await fetch(`?handler=Download&id=${globalId}`);
            if (!fileResp.ok) throw new Error(fileResp.status === 404 ? 'ДАННЫЕ УДАЛЕНЫ ИЛИ ПРОСРОЧЕНЫ' : 'ОШИБКА ПОТОКА');

            const reader = fileResp.body.getReader();

            if (fileMeta.type === 'message') {
                await handleMessageDecrypt(reader, fileKey, fileIvBase);
                document.getElementById('lockedState').classList.add('hidden');
                document.getElementById('messageArea').classList.remove('hidden');
            } else if (fileMeta.type === 'image') {
                document.getElementById('btnReveal').classList.add('hidden');
                document.getElementById('status').innerText = 'РЕНДЕРИНГ ИЗОБРАЖЕНИЯ...';
                await handleImageDecrypt(reader, fileKey, fileIvBase, fileMeta.filename);
                document.getElementById('lockedState').classList.add('hidden');
                document.getElementById('imageArea').classList.remove('hidden');
            } else {
                document.getElementById('btnReveal').classList.add('hidden');
                const statusEl = document.getElementById('status');
                const nameEl = document.createElement('b');
                nameEl.className = 'text-emerald-400';
                nameEl.textContent = fileMeta.filename;
                statusEl.textContent = 'СКАЧИВАНИЕ: ';
                statusEl.appendChild(nameEl);

                await handleFileDownload(reader, fileKey, fileIvBase, fileMeta.filename, fileMeta.size);
                document.getElementById('lockedState').classList.add('hidden');
                document.getElementById('fileSuccessArea').classList.remove('hidden');
                document.getElementById('dlFilename').innerText = fileMeta.filename;
            }
        } catch (err) {
            console.error(err);
            document.getElementById('lockedState').classList.add('hidden');
            document.getElementById('errorArea').classList.remove('hidden');
            document.getElementById('errorText').innerText = err.message;
        }
    }

    async function decryptChunk(data, key, ivBase, index) {
        const iv = CryptoUtils.deriveIv(ivBase, index);
        return await window.crypto.subtle.decrypt({ name: 'AES-GCM', iv: iv }, key, data);
    }

    function copyMessage() {
        const text = document.getElementById('messageContent').innerText;
        navigator.clipboard.writeText(text);
    }


    // Линейное O(N) накопление потока в один переиспользуемый буфер чанка
    async function processEncryptedStream(reader, key, ivBase, onDecryptedChunk) {
        const chunkBuffer = new Uint8Array(ENCRYPTED_CHUNK_SIZE);
        let filled = 0;
        let chunkIndex = 0;

        while (true) {
            const { done, value } = await reader.read();
            if (done) break;

            let srcOffset = 0;
            while (srcOffset < value.length) {
                const toCopy = Math.min(ENCRYPTED_CHUNK_SIZE - filled, value.length - srcOffset);
                chunkBuffer.set(value.subarray(srcOffset, srcOffset + toCopy), filled);
                filled += toCopy;
                srcOffset += toCopy;

                if (filled === ENCRYPTED_CHUNK_SIZE) {
                    const decrypted = await decryptChunk(chunkBuffer, key, ivBase, chunkIndex++);
                    await onDecryptedChunk(decrypted);
                    filled = 0;
                }
            }
        }

        if (filled > 0) {
            const decrypted = await decryptChunk(chunkBuffer.subarray(0, filled), key, ivBase, chunkIndex);
            await onDecryptedChunk(decrypted);
        }
    }

    async function handleMessageDecrypt(reader, key, ivBase) {
        const decryptedParts = [];
        await processEncryptedStream(reader, key, ivBase, async (decrypted) => {
            decryptedParts.push(decrypted);
        });
        const blob = new Blob(decryptedParts);
        document.getElementById('messageContent').innerText = await blob.text();
    }

    async function handleImageDecrypt(reader, key, ivBase, filename) {
        const decryptedParts = [];
        await processEncryptedStream(reader, key, ivBase, async (decrypted) => {
            decryptedParts.push(decrypted);
        });

        let mime = 'image/png';
        if (filename.match(/\.jpe?g$/i)) mime = 'image/jpeg';
        if (filename.match(/\.webp$/i)) mime = 'image/webp';
        if (filename.match(/\.gif$/i)) mime = 'image/gif';

        const blob = new Blob(decryptedParts, { type: mime });
        const url = URL.createObjectURL(blob);
        document.getElementById('secretImageDisplay').src = url;

        const btnDl = document.getElementById('btnDownloadImage');
        btnDl.href = url;
        btnDl.download = filename || 'secret-image.png';
    }

    async function handleFileDownload(reader, key, ivBase, filename, size) {
        const fileStream = streamSaver.createWriteStream(filename, { size: size });
        const writer = fileStream.getWriter();

        try {
            await processEncryptedStream(reader, key, ivBase, async (decrypted) => {
                await writer.write(new Uint8Array(decrypted));
            });
            await writer.close();
        } catch (e) {
            console.error('Stream Error:', e);
            writer.abort(e);
            throw new Error('ОБРЫВ СОЕДИНЕНИЯ');
        }
    }

    // Экспорт функций для inline-обработчиков в разметке
    window.processSecret = processSecret;
    window.decryptWithPassword = decryptWithPassword;
    window.copyMessage = copyMessage;
})();