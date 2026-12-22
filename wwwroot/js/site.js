// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.



document.addEventListener('error', event => {
    const image = event.target;
    if (image instanceof HTMLImageElement && image.dataset.fallbackImage) {
        const fallback = image.dataset.fallbackImage;
        delete image.dataset.fallbackImage;
        image.src = fallback;
    }
}, true);

document.addEventListener('click', event => {
    const backLink = event.target instanceof Element ? event.target.closest('.js-safe-back') : null;
    if (backLink) {
        event.preventDefault();
        const fallback = backLink.getAttribute('data-fallback-url') || '/';
        try {
            if (document.referrer && new URL(document.referrer).origin === window.location.origin && window.history.length > 1) {
                window.history.back();
                return;
            }
        } catch {
            // Fall through to safe fallback URL
        }
        window.location.assign(fallback);
        return;
    }

    const target = event.target instanceof Element ? event.target.closest('[data-confirm]') : null;
    if (target && !window.confirm(target.getAttribute('data-confirm'))) {
        event.preventDefault();
    }
});

document.addEventListener('submit', event => {
    const form = event.target;
    if (event.defaultPrevented || !(form instanceof HTMLFormElement) || form.dataset.ajax === 'true') {
        return;
    }
    if (form.dataset.submitting === 'true') {
        event.preventDefault();
        return;
    }
    if (typeof form.checkValidity === 'function' && !form.checkValidity()) {
        return;
    }
    if (window.jQuery && window.jQuery.validator && window.jQuery(form).data('validator') && !window.jQuery(form).valid()) {
        return;
    }
    form.dataset.submitting = 'true';
    const submitButtons = form.querySelectorAll('button[type="submit"], input[type="submit"]');
    // Defer disabling submit buttons until after the browser serializes the clicked submitter's name/value.
    window.setTimeout(() => {
        submitButtons.forEach(button => {
            if (button.disabled) {
                return;
            }
            button.disabled = true;
            if (button instanceof HTMLButtonElement) {
                const loadingText = button.dataset.loadingText || 'Processing…';
                button.innerHTML = `<span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>${loadingText}`;
            }
        });
    }, 0);
});



