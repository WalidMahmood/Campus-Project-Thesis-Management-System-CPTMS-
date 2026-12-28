// CPTMS - Campus Project & Thesis Management System
// Client-side initialization scripts

document.addEventListener('DOMContentLoaded', function () {
    // Success messages close after 5 seconds. Errors stay until the user closes them.
    const alertElements = document.querySelectorAll('.alert-success.alert-dismissible');
    alertElements.forEach(alert => {
        setTimeout(() => {
            const bsAlert = new bootstrap.Alert(alert);
            bsAlert.close();
        }, 5000);
    });
});

// Send a form only once, even when the button is clicked twice.
document.addEventListener('submit', function (event) {
    const form = event.target;
    if (event.defaultPrevented || form.method !== 'post') {
        return;
    }
    if (form.dataset.sent === 'yes') {
        event.preventDefault();
        return;
    }
    form.dataset.sent = 'yes';
});

// Coming back with the browser's Back button makes the forms usable again.
window.addEventListener('pageshow', function () {
    document.querySelectorAll('form').forEach(form => delete form.dataset.sent);
});
