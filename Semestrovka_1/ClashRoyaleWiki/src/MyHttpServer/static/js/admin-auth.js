document.addEventListener('DOMContentLoaded', () => {
    const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
    const SLUG_REGEX = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
    const HIT_SPEED_REGEX = /^(?:[-—]|(?:0\.[1-9]\d?|[1-9]\d?(?:\.\d{1,2})?)s)$/;
    const IMAGE_URL_REGEX = /^(?!.*\.\.)(?:\/images\/[a-zA-Z0-9._/-]+|https?:\/\/\S+)\.(?:png|webp|jpe?g)$/i;

    const ALLOWED_EXTS = ['.png', '.webp', '.jpg', '.jpeg'];
    const MAX_FILE_BYTES = 5 * 1024 * 1024; // 5 МБ
    const MAX_DESCRIPTION_LEN = 1000;
    const MAX_STRATEGY_LEN = 500;

    function showClientError(box, messages) {
        if (!box) return;
        box.textContent = Array.isArray(messages) ? messages.join(' ') : messages;
        box.classList.remove('alert--hidden');
        box.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }

    function clearClientError(form, box) {
        if (box) {
            box.textContent = '';
            box.classList.add('alert--hidden');
        }
        const serverBox = document.getElementById('server-error-box');
        if (serverBox) {
            serverBox.classList.add('alert--hidden');
        }
        if (form) {
            form.querySelectorAll('.filter-panel__input--invalid')
                .forEach(el => el.classList.remove('filter-panel__input--invalid'));
        }
    }

    function markInvalid(input) {
        if (input) input.classList.add('filter-panel__input--invalid');
    }

    async function submitFormAjax(form, errorBox, loadingText = 'Сохранение...') {
        const submitBtn = form.querySelector('button[type="submit"]');
        const originalText = submitBtn ? submitBtn.textContent : '';

        if (submitBtn) {
            submitBtn.disabled = true;
            submitBtn.textContent = loadingText;
        }

        try {
            const body = new URLSearchParams(new FormData(form));
            const response = await fetch(form.action, {
                method: 'POST',
                headers: {
                    'X-Requested-With': 'XMLHttpRequest',
                    'Accept': 'application/json',
                    'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8'
                },
                body
            });

            const contentType = response.headers.get('Content-Type') || '';
            if (!contentType.includes('application/json')) {
                if (response.redirected) {
                    window.location.href = response.url;
                    return;
                }
                showClientError(errorBox, 'Сервер вернул неожиданный ответ. Попробуйте обновить страницу.');
                return;
            }

            const data = await response.json();

            if (data.success) {
                window.location.href = data.redirectUrl || '/admin';
                return;
            }

            if (response.status === 401 && data.redirectUrl) {
                window.location.href = data.redirectUrl;
                return;
            }

            const message = data.message
                || (Array.isArray(data.errors) ? data.errors.join(' ') : null)
                || 'Проверьте корректность введённых данных.';
            showClientError(errorBox, message);
        } catch {
            showClientError(errorBox, 'Не удалось связаться с сервером. Проверьте подключение.');
        } finally {
            if (submitBtn) {
                submitBtn.disabled = false;
                submitBtn.textContent = originalText;
            }
        }
    }

    // подтверждение удаления
    document.querySelectorAll('.js-delete-form').forEach(form => {
        form.addEventListener('submit', (e) => {
            if (!window.confirm('Удалить выбранную запись? Это действие нельзя отменить.')) {
                e.preventDefault();
            }
        });
    });

    // страница входа и  AJAX
    const loginForm = document.getElementById('login-form');
    if (loginForm) {
        const emailInput = document.getElementById('login-email');
        const passwordInput = document.getElementById('login-password');
        const errorBox = document.getElementById('client-error-box');

        loginForm.addEventListener('submit', async (e) => {
            e.preventDefault();
            clearClientError(loginForm, errorBox);
            const errors = [];

            const email = emailInput ? emailInput.value.trim() : '';
            if (!email || email.length > 100 || !EMAIL_REGEX.test(email)) {
                errors.push('Введите корректный Email (до 100 символов, напр.: admin@clash.ru).');
                markInvalid(emailInput);
            }

            const password = passwordInput ? passwordInput.value : '';
            if (password.length < 4 || password.length > 128) {
                errors.push('Пароль должен содержать от 4 до 128 символов.');
                markInvalid(passwordInput);
            }

            if (errors.length > 0) {
                showClientError(errorBox, errors);
                return;
            }

            await submitFormAjax(loginForm, errorBox, 'Вход...');
        });
    }

    // создание / редактирование карты 
    const saveCardForm = document.getElementById('save-card-form');
    if (!saveCardForm) return;

    const cardErrorBox = document.getElementById('client-error-box');
    const nameInput = document.getElementById('card-name');
    const slugInput = document.getElementById('card-slug');
    const elixirInput = document.getElementById('card-elixir');
    const yearInput = document.getElementById('card-year');
    const iconUrlInput = document.getElementById('card-icon-url');
    const descInput = document.getElementById('card-description');
    const hitSpeedInput = document.getElementById('stat-hit-speed');

    const fileInput = document.getElementById('card-image-file');
    const previewImg = document.getElementById('card-image-preview');
    const base64Input = document.getElementById('image-base64-input');
    const extInput = document.getElementById('image-ext-input');

    saveCardForm.querySelectorAll('.js-enum-select').forEach(select => {
        const selectedValue = select.dataset.selected;
        if (selectedValue && selectedValue !== '0') {
            select.value = selectedValue;
        }
    });

    function updatePreviewVisibility() {
        if (!previewImg) return;
        const src = previewImg.getAttribute('src');
        previewImg.style.display = src && src.trim() !== '' ? 'block' : 'none';
    }

    function resetUploadedFile() {
        if (base64Input) base64Input.value = '';
        if (extInput) extInput.value = '';
        if (previewImg) {
            const fallbackUrl = iconUrlInput ? iconUrlInput.value.trim() : '';
            previewImg.setAttribute('src', fallbackUrl);
            updatePreviewVisibility();
        }
    }

    updatePreviewVisibility();

    if (iconUrlInput && previewImg) {
        iconUrlInput.addEventListener('input', () => {
            const url = iconUrlInput.value.trim();
            if (!base64Input || !base64Input.value) {
                previewImg.setAttribute('src', url);
                updatePreviewVisibility();
            }
        });
    }

    if (fileInput) {
        fileInput.addEventListener('change', () => {
            clearClientError(saveCardForm, cardErrorBox);

            const file = fileInput.files && fileInput.files[0];
            if (!file) {
                resetUploadedFile();
                return;
            }

            const dotIndex = file.name.lastIndexOf('.');
            const ext = dotIndex >= 0 ? file.name.slice(dotIndex).toLowerCase() : '';
            if (!ALLOWED_EXTS.includes(ext)) {
                resetUploadedFile();
                fileInput.value = '';
                showClientError(cardErrorBox, 'Допустимые форматы изображений: .png, .webp, .jpg, .jpeg.');
                return;
            }

            if (file.size > MAX_FILE_BYTES) {
                resetUploadedFile();
                fileInput.value = '';
                showClientError(cardErrorBox, 'Размер изображения не должен превышать 5 МБ.');
                return;
            }

            const reader = new FileReader();
            reader.onload = () => {
                const dataUrl = String(reader.result || '');
                if (base64Input) base64Input.value = dataUrl;
                if (extInput) extInput.value = ext;
                if (previewImg) {
                    previewImg.setAttribute('src', dataUrl);
                    updatePreviewVisibility();
                }
            };
            reader.readAsDataURL(file);
        });
    }

    //  WYSIWYG редакторр Quill.js
    const editorContainer = document.getElementById('strategy-editor');
    const editorWrap = document.getElementById('strategy-editor-wrap');
    const strategyHiddenInput = document.getElementById('strategy-html-input');
    const strategyCounter = document.getElementById('strategy-char-counter');
    let quill = null;

    function getStrategyPlainText() {
        if (!quill) return '';
        return quill.getText().trim();
    }

    function updateStrategyCounter() {
        if (!strategyCounter) return;
        const len = getStrategyPlainText().length;
        strategyCounter.textContent = `${len} / ${MAX_STRATEGY_LEN}`;
        strategyCounter.classList.toggle('filter-panel__counter--warn', len >= 420 && len <= MAX_STRATEGY_LEN);
        strategyCounter.classList.toggle('filter-panel__counter--limit', len > MAX_STRATEGY_LEN);
    }

    if (editorContainer && typeof Quill !== 'undefined') {
        quill = new Quill(editorContainer, {
            theme: 'snow',
            placeholder: 'Напишите тактический разбор, синергии и контрмеры...',
            modules: {
                toolbar: [
                    [{ header: [2, 3, false] }],
                    ['bold', 'italic', 'underline'],
                    [{ list: 'ordered' }, { list: 'bullet' }],
                    ['clean']
                ]
            }
        });

        updateStrategyCounter();
        quill.on('text-change', updateStrategyCounter);
    }

    // валидация перед, AJAX-сохранение
    saveCardForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        clearClientError(saveCardForm, cardErrorBox);
        const errors = [];

        if (quill && strategyHiddenInput) {
            const plainText = getStrategyPlainText();
            if (plainText.length > MAX_STRATEGY_LEN) {
                errors.push(`Экспертная стратегия не должна превышать ${MAX_STRATEGY_LEN} символов (сейчас: ${plainText.length}).`);
                markInvalid(editorWrap);
            }
            strategyHiddenInput.value = plainText.length > 0 ? quill.root.innerHTML : '';
        }

        const name = nameInput ? nameInput.value.trim() : '';
        if (name.length < 2 || name.length > 100) {
            errors.push('Название карты должно содержать от 2 до 100 символов.');
            markInvalid(nameInput);
        }

        const slug = slugInput ? slugInput.value.trim().toLowerCase() : '';
        if (slugInput) slugInput.value = slug;
        if (!slug || slug.length > 64 || !SLUG_REGEX.test(slug)) {
            errors.push('Slug должен содержать только строчные латинские буквы, цифры и дефисы (до 64 символов, напр.: hog-rider).');
            markInvalid(slugInput);
        }

        const elixir = elixirInput ? Number(elixirInput.value) : NaN;
        if (!Number.isInteger(elixir) || elixir < 1 || elixir > 10) {
            errors.push('Стоимость эликсира должна быть целым числом от 1 до 10.');
            markInvalid(elixirInput);
        }

        const year = yearInput ? Number(yearInput.value) : NaN;
        if (!Number.isInteger(year) || year < 2016 || year > 2030) {
            errors.push('Год выхода должен быть в диапазоне от 2016 до 2030.');
            markInvalid(yearInput);
        }

        const iconUrl = iconUrlInput ? iconUrlInput.value.trim() : '';
        const hasUploadedImage = base64Input && base64Input.value.trim().length > 0;
        if (!hasUploadedImage) {
            if (!iconUrl) {
                errors.push('Укажите путь к картинке карты или загрузите файл с ПК.');
                markInvalid(iconUrlInput);
            } else if (iconUrl.length > 255 || !IMAGE_URL_REGEX.test(iconUrl)) {
                errors.push('Путь к картинке должен быть до 255 символов, начинаться с /images/ (или https://) и заканчиваться на .png, .webp или .jpg.');
                markInvalid(iconUrlInput);
            }
        }

        const desc = descInput ? descInput.value.trim() : '';
        if (desc.length === 0 || desc.length > MAX_DESCRIPTION_LEN) {
            errors.push(`Описание карты обязательно и не должно превышать ${MAX_DESCRIPTION_LEN} символов.`);
            markInvalid(descInput);
        }

        const hitSpeed = hitSpeedInput ? hitSpeedInput.value.trim() : '';
        if (!hitSpeed || hitSpeed.length > 20 || !HIT_SPEED_REGEX.test(hitSpeed)) {
            errors.push('Скорость атаки должна быть в формате "1.6s", "0.4s", "-" или "—".');
            markInvalid(hitSpeedInput);
        }

        if (errors.length > 0) {
            showClientError(cardErrorBox, errors);
            return;
        }

        await submitFormAjax(saveCardForm, cardErrorBox, 'Сохранение...');
    });
});