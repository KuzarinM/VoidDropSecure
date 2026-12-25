// Страница «Index» — создание секрета: загрузка/шифрование, прогресс, результат.
(function () {
    'use strict';

    // Активная вкладка ('file' | 'text' | 'image') — читается ui-utils.js
    window.currentMode = 'file';

    // switchTab из ui-utils не знает про currentMode — оборачиваем его
    const baseSwitchTab = window.switchTab;
    window.switchTab = function (mode) {
        window.currentMode = mode;
        baseSwitchTab(mode);
    };

    const CHUNK_SIZE = CryptoUtils.CHUNK_SIZE;

    function toggleQr() {
        document.getElementById('qrCollapse').classList.toggle('hidden');
    }

    function copyLink() {
        const copyText = document.getElementById('resultLink');
        copyText.select();
        navigator.clipboard.writeText(copyText.value);
        const btn = document.getElementById('btnCopy');
        const originalHtml = btn.innerHTML;
        btn.innerHTML = '<i class="bi bi-check-lg"></i>';
        btn.classList.add('text-emerald-400', 'border-emerald-400');
        setTimeout(() => {
            btn.innerHTML = originalHtml;
            btn.classList.remove('text-emerald-400', 'border-emerald-400');
        }, 2000);
    }

    function updateProgress(percent) {
        const bar = document.getElementById('progressBar');
        const txt = document.getElementById('progressText');
        if (bar) bar.style.width = percent + '%';
        if (txt) txt.innerText = percent + '%';
    }

    function generateQR(text) {
        const container = document.getElementById('qrcode');
        container.innerHTML = '';
        new QRCode(container, {
            text: text,
            width: 128,
            height: 128,
            colorDark: '#000000',
            colorLight: '#ffffff',
            correctLevel: QRCode.CorrectLevel.M
        });
    }

    function copyQrImage() {
        const container = document.getElementById('qrcode');
        const canvas = container.querySelector('canvas');
        if (!canvas) return;
        canvas.toBlob(async function (blob) {
            try {
                const item = new ClipboardItem({ 'image/png': blob });
                await navigator.clipboard.write([item]);
                alert('QR-КОД СКОПИРОВАН');
            } catch (e) {
                alert('ОШИБКА КОПИРОВАНИЯ (НУЖЕН HTTPS)');
            }
        });
    }
    async function executeActualUpload(captchaToken) {
        const btn = document.getElementById('btnSend');
        const progressBar = document.getElementById('progressBar');
        const progressArea = document.getElementById('progressArea');
        document.getElementById('resultArea').classList.add('hidden');

        let blobToSend = null;
        let filename = 'secret';
        let type = 'file';

        try {
            if (window.currentMode === 'file') {
                const fileInput = document.getElementById('fileInput');
                if (!fileInput.files[0]) { alert('Выберите файл!'); return; }
                blobToSend = fileInput.files[0];
                filename = blobToSend.name;
                type = 'file';
            } else if (window.currentMode === 'image') {
                if (!SecretImage.blob) { alert('Нет изображения для отправки!'); return; }
                blobToSend = SecretImage.blob;
                filename = SecretImage.blob.name || 'image.png';
                type = 'image';
            } else {
                const textVal = document.getElementById('textInput').value;
                if (!textVal) { alert('Введите текст!'); return; }
                blobToSend = new Blob([textVal], { type: 'text/plain' });
                filename = 'secure_message.txt';
                type = 'message';
            }

            const usePass = document.getElementById('usePassword').checked;
            const password = document.getElementById('senderPassword').value;
            if (usePass && !password) { alert('Введите пароль!'); return; }
            btn.disabled = true;
            btn.innerHTML = '<span class="animate-spin mr-2">/</span> ШИФРОВАНИЕ...';
            progressArea.classList.remove('hidden');
            updateProgress(0);

            const fileKey = await window.crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, true, ['encrypt', 'decrypt']);
            const fileIvBase = window.crypto.getRandomValues(new Uint8Array(12));
            let urlHashKey = null;
            let passwordSalt = null;
            let wrappedKeyBlob = null;

            if (usePass) {
                const urlKey = await window.crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, true, ['encrypt', 'decrypt']);
                const salt = window.crypto.getRandomValues(new Uint8Array(16));
                passwordSalt = CryptoUtils.toBase64(salt);
                const passKey = await CryptoUtils.deriveKeyFromPassword(password, salt, CryptoUtils.DEFAULT_PBKDF2_ITERATIONS);
                const rawFileKey = await window.crypto.subtle.exportKey('raw', fileKey);
                const innerIv = window.crypto.getRandomValues(new Uint8Array(12));
                const innerEncrypted = await window.crypto.subtle.encrypt({ name: 'AES-GCM', iv: innerIv }, passKey, rawFileKey);
                const outerIv = window.crypto.getRandomValues(new Uint8Array(12));
                const innerBlob = new Uint8Array(innerIv.length + innerEncrypted.byteLength);
                innerBlob.set(innerIv);
                innerBlob.set(new Uint8Array(innerEncrypted), 12);
                const outerEncrypted = await window.crypto.subtle.encrypt({ name: 'AES-GCM', iv: outerIv }, urlKey, innerBlob);
                const finalBlob = new Uint8Array(outerIv.length + outerEncrypted.byteLength);
                finalBlob.set(outerIv);
                finalBlob.set(new Uint8Array(outerEncrypted), 12);
                wrappedKeyBlob = CryptoUtils.toBase64(finalBlob);
                const exportedUrlKey = await window.crypto.subtle.exportKey('jwk', urlKey);
                urlHashKey = exportedUrlKey.k;
            } else {
                const jwk = await window.crypto.subtle.exportKey('jwk', fileKey);
                urlHashKey = jwk.k;
            }

            const metaObj = {
                filename: filename,
                size: blobToSend.size,
                iv: CryptoUtils.toBase64(fileIvBase),
                type: type
            };
            if (usePass) {
                metaObj.kdfIterations = CryptoUtils.DEFAULT_PBKDF2_ITERATIONS;
            }
            const metaDataString = JSON.stringify(metaObj);

            // 1. Отправка метаданных
            const initResp = await fetch('?handler=Init', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    meta: metaDataString,
                    ttl: parseInt(document.getElementById('ttl').value, 10),
                    limit: parseInt(document.getElementById('limit').value, 10),
                    passwordSalt: passwordSalt,
                    wrappedKey: wrappedKeyBlob,
                    captchaToken: captchaToken
                })
            });

            if (!initResp.ok) {
                const errorMsg = await initResp.text();
                throw new Error(errorMsg || 'Ошибка инициализации');
            }

            const { id } = await initResp.json();

            // 2. Отправка зашифрованных чанков
            let offset = 0;
            let chunkIndex = 0;
            while (offset < blobToSend.size) {
                const chunkBlob = blobToSend.slice(offset, offset + CHUNK_SIZE);
                const chunkBuffer = await chunkBlob.arrayBuffer();
                const chunkIv = CryptoUtils.deriveIv(fileIvBase, chunkIndex);
                const encryptedChunk = await window.crypto.subtle.encrypt({ name: 'AES-GCM', iv: chunkIv }, fileKey, chunkBuffer);
                const chunkResp = await fetch(`?handler=Chunk&id=${encodeURIComponent(id)}`, { method: 'POST', body: encryptedChunk });
                if (!chunkResp.ok) throw new Error('ОШИБКА ЗАГРУЗКИ ЧАСТИ');
                offset += CHUNK_SIZE;
                chunkIndex++;
                updateProgress(Math.min(100, Math.round((offset / blobToSend.size) * 100)));
            }

            const finalizeResp = await fetch(`?handler=Finalize&id=${encodeURIComponent(id)}`, { method: 'POST' });
            if (!finalizeResp.ok) throw new Error('ОШИБКА ФИНАЛИЗАЦИИ ЗАГРУЗКИ');

            // 3. Ссылка с ключом в хэше
            const link = `${window.location.origin}/view/${id}#${urlHashKey}`;
            document.getElementById('resultLink').value = link;
            document.getElementById('resultArea').classList.remove('hidden');
            generateQR(link);

        } catch (err) {
            console.error(err);
            alert('ОШИБКА: ' + err.message);
            if (progressBar) progressBar.classList.add('bg-red-500');
        } finally {
            btn.disabled = false;
            btn.innerHTML = '<i class="bi bi-shield-check-fill"></i> ЗАШИФРОВАТЬ И ОТПРАВИТЬ';
            progressArea.classList.add('hidden');
            if (progressBar) progressBar.classList.remove('bg-red-500');
        }
    }

    // Основная кнопка: проверка ввода и запуск загрузки (с капчей, если включена)
    async function startUpload() {
        if (window.currentMode === 'file' && !document.getElementById('fileInput').files[0]) { alert('Выберите файл!'); return; }
        if (window.currentMode === 'image' && !SecretImage.blob) { alert('Нет изображения для отправки!'); return; }
        if (window.currentMode === 'text' && !document.getElementById('textInput').value) { alert('Введите текст!'); return; }

        showCaptcha(executeActualUpload);
    }

    // Экспорт функций для inline-обработчиков в разметке
    window.toggleQr = toggleQr;
    window.copyLink = copyLink;
    window.copyQrImage = copyQrImage;
    window.startUpload = startUpload;

    // Инициализация страницы
    document.addEventListener('DOMContentLoaded', function () {
        initImagePaste();
        initDropZone('dropZone', 'fileInput');
    });
})();