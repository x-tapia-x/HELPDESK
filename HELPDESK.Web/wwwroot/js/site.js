// Presentation aids only. All permissions and validation remain server-side.
for (const form of document.querySelectorAll('[data-state-form]')) {
    const select = form.querySelector('[name="nuevoEstado"]');
    const reason = form.querySelector('[name="motivo"]');
    const requiredMark = form.querySelector('#motivo-obligatorio');
    const button = form.querySelector('[data-confirm-state]');
    if (!select || !reason || !button) continue;

    function updateReason() {
        const option = select.options[select.selectedIndex];
        const required = option?.dataset.requiereMotivo === 'true';
        reason.required = required;
        if (requiredMark) requiredMark.hidden = !required;
        reason.setCustomValidity(required && !reason.value.trim()
            ? 'Indica un motivo o explicación de la solución.' : '');
        button.textContent = select.value ? option.textContent.trim() : 'Actualizar estado';
    }

    select.addEventListener('change', updateReason);
    reason.addEventListener('input', updateReason);
    updateReason();
}

document.addEventListener('submit', function (event) {
    const button = event.submitter || event.target.querySelector('button[type="submit"]');
    if (!button) return;
    let message = button.dataset.confirm;
    if (button.hasAttribute('data-confirm-state')) {
        const select = event.target.querySelector('[name="nuevoEstado"]');
        if (select && select.value) {
            message = '¿Confirmar esta acción: ' + select.options[select.selectedIndex].text + '?';
        }
    }
    if (message && !window.confirm(message)) event.preventDefault();
});

// Clear visual feedback for the selected visibility; never alter submitted fields.
for (const form of document.querySelectorAll('.comment-composer')) {
    const select = form.querySelector('[name="tipoComentario"]');
    const help = form.querySelector('#visibilidad-ayuda');
    const button = form.querySelector('[data-comment-submit]');
    if (!select || !help || !button) continue;
    const updateVisibility = () => {
        const internal = select.value === 'Interno';
        form.classList.toggle('is-private', internal);
        help.textContent = internal
            ? 'Solo el equipo autorizado puede consultar esta nota interna.'
            : 'El mensaje público será visible para las personas autorizadas de la incidencia.';
        button.textContent = internal ? 'Publicar nota interna' : 'Publicar comentario';
    };
    select.addEventListener('change', updateVisibility);
    updateVisibility();
}

// Display a non-interactive count only for fields that already declare maxlength.
for (const field of document.querySelectorAll('textarea[maxlength]')) {
    if (field.maxLength < 1) continue;
    const count = document.createElement('span');
    count.className = 'character-count';
    count.setAttribute('aria-hidden', 'true');
    const update = () => { count.textContent = `${field.value.length} / ${field.maxLength}`; };
    field.insertAdjacentElement('afterend', count);
    field.addEventListener('input', update);
    update();
}

// Only display the existing table hint when its container actually overflows.
const scrollTables = document.querySelectorAll('.table-scroll-hint + .table-responsive');
for (const wrapper of scrollTables) {
    const hint = wrapper.previousElementSibling;
    const update = () => {
        const overflowing = wrapper.scrollWidth > wrapper.clientWidth + 1;
        hint.classList.toggle('is-overflowing', overflowing);
        hint.classList.toggle('is-not-overflowing', !overflowing);
    };
    update();
    if ('ResizeObserver' in window) {
        const observer = new ResizeObserver(update);
        observer.observe(wrapper);
        const table = wrapper.querySelector('table');
        if (table) observer.observe(table);
    } else {
        window.addEventListener('resize', update);
    }
}

// The mobile navigation remains Bootstrap Collapse. Escape returns focus to its toggle.
const menu = document.getElementById('app-menu');
const menuToggle = document.querySelector('[data-bs-target="#app-menu"]');
if (menu && menuToggle) {
    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || !menu.classList.contains('show') || !menuToggle.getClientRects().length) return;
        if (!menu.contains(document.activeElement) && document.activeElement !== menuToggle) return;
        if (!window.bootstrap?.Collapse) return;
        window.bootstrap.Collapse.getOrCreateInstance(menu, { toggle: false }).hide();
        menuToggle.focus();
        event.preventDefault();
    });
}

// Section links keep their native fragment behavior and focus the destination for keyboard users.
const sectionLinks = [...document.querySelectorAll('.detail-nav a[href^="#"]')];
function updateSectionLink() {
    for (const link of sectionLinks) {
        const active = location.hash ? link.hash === location.hash : link.hash === '#resumen';
        link.classList.toggle('is-current', active);
        if (active) link.setAttribute('aria-current', 'location');
        else link.removeAttribute('aria-current');
    }
}
for (const link of sectionLinks) {
    link.addEventListener('click', () => {
        const section = document.getElementById(link.hash.slice(1));
        if (section) section.focus({ preventScroll: true });
    });
}
if (sectionLinks.length) {
    window.addEventListener('hashchange', updateSectionLink);
    updateSectionLink();
}

// Progressive disclosure: active advanced filters stay visible after every GET request.
// Closing this section never disables controls or changes their values.
for (const details of document.querySelectorAll('[data-advanced-filters]')) {
    const fields = [...details.querySelectorAll('input[name], select[name]')];
    const badge = details.querySelector('[data-advanced-count]');
    const countActive = () => fields.filter(field => field.value.trim() !== '').length;
    const updateBadge = () => {
        const active = countActive();
        if (badge) badge.textContent = active ? `${active} con valor` : '';
    };
    details.open = countActive() > 0;
    details.addEventListener('change', updateBadge);
    details.addEventListener('input', updateBadge);
    details.addEventListener('invalid', () => { details.open = true; }, true);
    updateBadge();
}
