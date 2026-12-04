// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

document.addEventListener('error', event => {
    const image = event.target;
    if (image instanceof HTMLImageElement && image.dataset.fallbackImage) {
        const fallback = image.dataset.fallbackImage;
        delete image.dataset.fallbackImage;
        image.src = fallback;
    }
}, true);
