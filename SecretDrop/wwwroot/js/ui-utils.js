// Общие UI-утилиты, используемые на нескольких страницах (Index, Request).
(function () {
    'use strict';

    // --- Конфиг страницы ---
    // Значения передаются из Razor-представлений через скрытый элемент #app-data
    // с data-атрибутами (data-captcha-enabled, data-captcha-site-key).
    function getAppConfig() {
        const el = document.getElementById('app-data');
        if (!el) {
            return { captchaEnabled: false, captchaSiteKey: '' };
        }
        return {
            captchaEnabled: el.dataset.captchaEnabled === 'true',
            captchaSiteKey: el.dataset.captchaSiteKey || ''
        };
    }
    window.getAppConfig = getAppConfig;

    // --- Вкладки (ФАЙЛ / ТЕКСТ / ФОТО) ---
    window.switchTab = function (mode) {
        ['file', 'text', 'image'].forEach(t => {
            const btn = document.getElementById(`tab-${t}`);
            const pane = document.getElementById(`pane-${t}`);
            if (!btn || !pane) return;
            btn.classList.toggle('active-tab', mode === t);
            btn.classList.toggle('text-zinc-500', mode !== t);
            pane.classList.toggle('hidden', mode !== t);
        });
    };

    // --- Показ/скрытие блока с паролем ---
    window.togglePassword = function (chk) {
        const block = document.getElementById('passwordBlock');
        const passInput = document.getElementById('senderPassword');
        if (chk.checked) {
            block.classList.remove('hidden');
            setTimeout(() => passInput.focus(), 50);
        } else {
            block.classList.add('hidden');
            if (passInput) passInput.value = '';
        }
    };

    // --- Изображения: выбор, вставка (Ctrl+V) и предпросмотр ---
    const SecretImage = {
        blob: null,
        process(file) {
            if (!file.type.startsWith('image/')) {
                alert('Только изображения!');
                return;
            }
            this.blob = file;
            const reader = new FileReader();
            reader.onload = (e) => {
                const placeholder = document.getElementById('imagePreviewPlaceholder');
                if (placeholder) placeholder.classList.add('hidden');
                const img = document.getElementById('imagePreview');
                if (img) {
                    img.src = e.target.result;
                    img.classList.remove('hidden');
                }
            };
            reader.readAsDataURL(file);
        },
        handleSelect(input) {
            if (input.files && input.files[0]) {
                this.process(input.files[0]);
            }
        }
    };
    window.SecretImage = SecretImage;
    window.handleImageSelect = function (input) {
        SecretImage.handleSelect(input);
    };

    // Вставка картинки (Ctrl+V) в активную вкладку «ФОТО»
    window.initImagePaste = function () {
        document.addEventListener('paste', function (e) {
            if (window.currentMode !== 'image') return;
            const clipboard = e.clipboardData || (e.originalEvent && e.originalEvent.clipboardData) || null;
            if (!clipboard) return;
            for (const item of clipboard.items) {
                if (item.kind === 'file' && item.type.startsWith('image/')) {
                    SecretImage.process(item.getAsFile());
                    e.preventDefault();
                    return;
                }
            }
        });
    };

    // Drag & Drop для зоны загрузки файлов
    window.initDropZone = function (zoneId, fileInputId) {
        const zone = document.getElementById(zoneId);
        if (!zone) return;
        ['dragenter', 'dragover', 'dragleave', 'drop'].forEach(eventName => {
            zone.addEventListener(eventName, e => { e.preventDefault(); e.stopPropagation(); }, false);
        });
        zone.addEventListener('dragover', () => zone.classList.add('dragover'));
        zone.addEventListener('dragleave', () => zone.classList.remove('dragover'));
        zone.addEventListener('drop', e => {
            zone.classList.remove('dragover');
            const input = document.getElementById(fileInputId);
            input.files = e.dataTransfer.files;
            window.updateFileName(input);
        });
    };

    // --- Cloudflare Turnstile (CAPTCHA) ---
    // Использует на странице модалку #captchaModal и контейнер #captcha-container.
    // Если капча отключена или виджет недоступен — вызывает onSuccess(null) без модалки.
    let captchaWidgetId = null;
    window.showCaptcha = function (onSuccess) {
        const config = getAppConfig();
        if (!config.captchaEnabled || typeof window.turnstile === 'undefined') {
            onSuccess(null);
            return;
        }
        const modalEl = document.getElementById('captchaModal');
        if (!modalEl || typeof bootstrap === 'undefined') {
            onSuccess(null);
            return;
        }
        const myModal = bootstrap.Modal.getOrCreateInstance(modalEl);
        myModal.show();
        if (captchaWidgetId !== null) {
            window.turnstile.remove(captchaWidgetId);
        }
        captchaWidgetId = window.turnstile.render('#captcha-container', {
            sitekey: config.captchaSiteKey,
            callback: function (token) {
                setTimeout(() => {
                    myModal.hide();
                    onSuccess(token);
                }, 500);
            }
        });
    };
    // --- Отображение имени выбранного файла под дроп-зоной ---
    // Текст по умолчанию можно задать через data-default-text на #fileNameDisplay
    window.updateFileName = function (input) {
        const display = document.getElementById('fileNameDisplay');
        if (!display) return;
        if (input.files && input.files[0]) {
            display.innerText = 'ВЫБРАН: ' + input.files[0].name;
            display.classList.add('text-emerald-400', 'font-bold');
        } else {
            display.innerText = display.dataset.defaultText || 'МАКС. РАЗМЕР: 5 ГБ';
            display.classList.remove('text-emerald-400', 'font-bold');
        }
    };
})();