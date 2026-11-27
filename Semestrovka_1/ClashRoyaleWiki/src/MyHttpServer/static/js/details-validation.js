document.addEventListener('DOMContentLoaded', () => {
    const IMAGE_URL_REGEX = /^(?!.*\.\.)(?:\/images\/[a-zA-Z0-9._/-]+|https?:\/\/\S+)\.(?:png|webp|jpe?g)$/i;

    const tabButtons = document.querySelectorAll('.js-form-tab-btn');
    const tabPanels = document.querySelectorAll('.js-form-panel');

    if (tabButtons.length > 0 && tabPanels.length > 0) {
        function activateTab(targetId) {
            tabButtons.forEach(btn => {
                const isTarget = btn.dataset.target === targetId;
                btn.classList.toggle('forms-showcase__tab--active', isTarget);
            });

            tabPanels.forEach(panel => {
                const isTarget = panel.id === targetId;
                panel.classList.toggle('forms-showcase__panel--hidden', !isTarget);
            });
        }

        activateTab(tabButtons[0].dataset.target);

        tabButtons.forEach(btn => {
            btn.addEventListener('click', () => activateTab(btn.dataset.target));
        });
    }

    // счётчик символов, валидация, AJAX-отправка формы 
    const addForm = document.getElementById('add-card-form');
    if (!addForm) return;

    const titleInput = document.getElementById('form-title-input');
    const cyclesInput = document.getElementById('cycles-input');
    const iconInput = document.getElementById('form-icon-input');
    const descInput = document.getElementById('ability-desc-input');
    const charCounter = document.getElementById('char-counter');
    const maxLen = 300;

    const errorBox = document.createElement('div');
    errorBox.className = 'alert alert--error alert--hidden';
    addForm.prepend(errorBox);

    function showError(message) {
        errorBox.textContent = message;
        errorBox.classList.remove('alert--hidden');
        errorBox.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }

    function updateCounter() {
        if (!descInput || !charCounter) return;
        const len = descInput.value.length;
        charCounter.textContent = `${len} / ${maxLen}`;
        charCounter.classList.toggle('filter-panel__counter--warn', len >= 240 && len < maxLen);
        charCounter.classList.toggle('filter-panel__counter--limit', len >= maxLen);
    }

    if (descInput) {
        updateCounter();
        descInput.addEventListener('input', updateCounter);
    }

    function markInvalid(input) {
        if (input) input.classList.add('filter-panel__input--invalid');
    }

    addForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        errorBox.classList.add('alert--hidden');

        const errors = [];
        addForm.querySelectorAll('.filter-panel__input--invalid')
            .forEach(el => el.classList.remove('filter-panel__input--invalid'));

        const title = titleInput ? titleInput.value.trim() : '';
        if (title.length < 2 || title.length > 100) {
            errors.push('Название формы должно содержать от 2 до 100 символов.');
            markInvalid(titleInput);
        }

        const cycles = cyclesInput ? Number(cyclesInput.value) : NaN;
        if (!Number.isInteger(cycles) || cycles < 1 || cycles > 10) {
            errors.push('Поле «Циклы / Эликсир» должно быть целым числом от 1 до 10.');
            markInvalid(cyclesInput);
        }

        const iconUrl = iconInput ? iconInput.value.trim() : '';
        if (iconUrl && (iconUrl.length > 255 || !IMAGE_URL_REGEX.test(iconUrl))) {
            errors.push('Путь к картинке формы должен быть до 255 символов, начинаться с /images/ (или https://) и заканчиваться на .png, .webp или .jpg.');
            markInvalid(iconInput);
        }

        const desc = descInput ? descInput.value.trim() : '';
        if (desc.length === 0 || desc.length > maxLen) {
            errors.push(`Описание способности обязательно и не должно превышать ${maxLen} символов.`);
            markInvalid(descInput);
        }

        if (errors.length > 0) {
            showError(errors.join(' '));
            return;
        }

        const submitBtn = addForm.querySelector('button[type="submit"]');
        const originalText = submitBtn ? submitBtn.textContent : '';
        if (submitBtn) {
            submitBtn.disabled = true;
            submitBtn.textContent = 'Добавление...';
        }

        try {
            const body = new URLSearchParams(new FormData(addForm));
            const response = await fetch(addForm.action, {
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
                showError('Сервер вернул неожиданный ответ. Попробуйте обновить страницу.');
                return;
            }

            const data = await response.json();
            if (data.success) {
                window.location.href = data.redirectUrl || window.location.href;
                return;
            }

            if (response.status === 401 && data.redirectUrl) {
                window.location.href = data.redirectUrl;
                return;
            }

            const message = data.message
                || (Array.isArray(data.errors) ? data.errors.join(' ') : null)
                || 'Не удалось добавить форму.';
            showError(message);
        } catch {
            showError('Ошибка соединения с сервером.');
        } finally {
            if (submitBtn) {
                submitBtn.disabled = false;
                submitBtn.textContent = originalText;
            }
        }
    });
});