// Страница «View»: получение метаданных, расшифровка и отображение данных.
(function () {
    'use strict';

    const CHUNK_SIZE = CryptoUtils.CHUNK_SIZE;
    const TAG_LENGTH = 16;
    const ENCRYPTED_CHUNK_SIZE = CHUNK_SIZE + TAG_LENGTH;

    let globalMeta = null;
    let globalId = null;

    async function processSecret() {
        globalId = window.location.pathname.split('/').pop();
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
            const salt = CryptoUtils.fromBase64(globalMeta.passwordSalt);
            const passKey = await CryptoUtils.deriveKeyFromPassword(password, salt);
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
                document.getElementById('status').innerHTML = `СКАЧИВАНИЕ: <b class="text-emerald-400">${fileMeta.filename}</b>`;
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
    async function handleMessageDecrypt(reader, key, ivBase) {
        let buffer = new Uint8Array(0);
        let chunkIndex = 0;
        const decryptedParts = [];
        while (true) {
            const { done, value } = await reader.read();
            if (done) break;
            const newBuf = new Uint8Array(buffer.length + value.length);
            newBuf.set(buffer);
            newBuf.set(value, buffer.length);
            buffer = newBuf;
            while (buffer.length >= ENCRYPTED_CHUNK_SIZE) {
                const chunk = buffer.slice(0, ENCRYPTED_CHUNK_SIZE);
                buffer = buffer.slice(ENCRYPTED_CHUNK_SIZE);
                const decrypted = await decryptChunk(chunk, key, ivBase, chunkIndex++);
                decryptedParts.push(decrypted);
            }
        }
        if (buffer.length > 0) {
            const decrypted = await decryptChunk(buffer, key, ivBase, chunkIndex);
            decryptedParts.push(decrypted);
        }
        const blob = new Blob(decryptedParts);
        document.getElementById('messageContent').innerText = await blob.text();
    }

    async function handleImageDecrypt(reader, key, ivBase, filename) {
        let buffer = new Uint8Array(0);
        let chunkIndex = 0;
        const decryptedParts = [];
        while (true) {
            const { done, value } = await reader.read();
            if (done) break;
            const newBuf = new Uint8Array(buffer.length + value.length);
            newBuf.set(buffer);
            newBuf.set(value, buffer.length);
            buffer = newBuf;
            while (buffer.length >= ENCRYPTED_CHUNK_SIZE) {
                const chunk = buffer.slice(0, ENCRYPTED_CHUNK_SIZE);
                buffer = buffer.slice(ENCRYPTED_CHUNK_SIZE);
                const decrypted = await decryptChunk(chunk, key, ivBase, chunkIndex++);
                decryptedParts.push(decrypted);
            }
        }
        if (buffer.length > 0) {
            const decrypted = await decryptChunk(buffer, key, ivBase, chunkIndex);
            decryptedParts.push(decrypted);
        }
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
        let buffer = new Uint8Array(0);
        let chunkIndex = 0;
        try {
            while (true) {
                const { done, value } = await reader.read();
                if (done) break;
                const newBuf = new Uint8Array(buffer.length + value.length);
                newBuf.set(buffer);
                newBuf.set(value, buffer.length);
                buffer = newBuf;
                while (buffer.length >= ENCRYPTED_CHUNK_SIZE) {
                    const chunk = buffer.slice(0, ENCRYPTED_CHUNK_SIZE);
                    buffer = buffer.slice(ENCRYPTED_CHUNK_SIZE);
                    const decrypted = await decryptChunk(chunk, key, ivBase, chunkIndex++);
                    await writer.write(new Uint8Array(decrypted));
                }
            }
            if (buffer.length > 0) {
                const decrypted = await decryptChunk(buffer, key, ivBase, chunkIndex);
                await writer.write(new Uint8Array(decrypted));
            }
            await writer.close();
        } catch (e) {
            console.error('Stream Error:', e);
            writer.abort(e);
            throw new Error('ОБРЫВ СОЕДИНЕНИЯ');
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

    // Экспорт функций для inline-обработчиков в разметке
    window.processSecret = processSecret;
    window.decryptWithPassword = decryptWithPassword;
    window.copyMessage = copyMessage;
})();