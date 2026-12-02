$(function () {
    const form = $('form[asp-action="Create"]');
    const createForm = form.length ? form : $('form').has('button[name="submitAction"]');

    window.showRmaFeedback = function (message, title = 'Notice') {
        $('#feedbackModalTitle').text(title);
        $('#feedbackModalMessage').text(message);
        bootstrap.Modal.getOrCreateInstance(document.getElementById('feedbackModal')).show();
    };

    function showValidation(errors) {
        const list = $('#validationModalErrors').empty();
        errors.forEach(error => $('<li>').text(error).appendTo(list));
        bootstrap.Modal.getOrCreateInstance(document.getElementById('validationModal')).show();
    }

    function validateSubmit() {
        const errors = [];
        const required = [
            ['SelectedLocation', 'Build location'],
            ['SelectedRequestType', 'Request type'],
            ['SelectedReason', 'Reason'],
            ['CustomerNumber', 'Customer number'],
            ['ShippingLocation', 'Ship to location'],
            ['ContactName', 'Contact name'],
            ['PhoneNumber', 'Phone number'],
            ['Email', 'Email'],
            ['DetailedCustomerComplaint', 'Customer complaint']
        ];

        required.forEach(([id, label]) => {
            const input = $('#' + id);
            input.removeClass('is-invalid');
            if (!String(input.val() || '').trim()) {
                errors.push(label + ' is required.');
                input.addClass('is-invalid');
            }
        });

        const email = String($('#Email').val() || '').trim();
        if (email && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
            errors.push('Enter a valid email address.');
            $('#Email').addClass('is-invalid');
        }

        return errors;
    }

    createForm.on('submit', function (event) {
        const submitter = event.originalEvent?.submitter;
        if (submitter?.value !== 'submit') {
            if (!String($('#SelectedLocation').val() || '').trim()) {
                event.preventDefault();
                $('#SelectedLocation').addClass('is-invalid');
                showValidation(['Build location is required to save a draft.']);
            }
            return;
        }

        const errors = validateSubmit();
        if (errors.length) {
            event.preventDefault();
            showValidation(errors);
        }
    });

    if (Array.isArray(window.rmaValidationErrors) && window.rmaValidationErrors.length) {
        showValidation(window.rmaValidationErrors);
    }
    if (window.rmaFeedbackMessage) {
        showRmaFeedback(window.rmaFeedbackMessage, 'Request saved');
    }
});
