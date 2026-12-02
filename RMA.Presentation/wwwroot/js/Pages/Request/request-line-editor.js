$(function () {
    const modalElement = document.getElementById('rmaLineEditorModal');
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    const resultsBody = $('#invoiceLineResults');
    let invoiceLines = [];
    let selectedInvoiceLine = null;
    let selectedInvoiceCustomerNumber = null;

    function setMessage(message) {
        $('#invoiceLineLookupMessage').text(message || '');
    }

    function resetEditor() {
        selectedInvoiceLine = null;
        selectedInvoiceCustomerNumber = null;
        invoiceLines = [];
        $('#lineNoInvoice').prop('checked', false);
        $('#lineInvoiceNumber, #lineSequence, #linePartNumber, #lineQuantity, #lineUnitPrice, #lineUnitCost, #lineAction, #lineReturnCode').val('');
        $('#lineBuiltLocation').val('');
        $('#lineGenerateCar').prop('checked', false);
        resultsBody.empty();
        $('#invoiceLineResultsContainer').addClass('d-none');
        $('#lineAction').val('C');
        setMessage('');
        updateInvoiceMode();
    }

    function updateInvoiceMode() {
        const noInvoice = $('#lineNoInvoice').is(':checked');
        $('#invoiceLineLookup').toggleClass('d-none', noInvoice);
        $('#lineSequence').closest('.form-group').toggleClass('d-none', noInvoice);
        $('#linePartNumber').prop('readonly', !noInvoice);
        $('#lineUnitCost').prop('readonly', !noInvoice);
        if (noInvoice) {
            selectedInvoiceLine = null;
            $('#lineInvoiceNumber, #lineSequence').val('');
            $('#linePartNumber, #lineUnitPrice, #lineUnitCost').val('').removeClass('is-invalid');
            resultsBody.empty();
            $('#invoiceLineResultsContainer').addClass('d-none');
        }
    }

    function escapeHtml(value) {
        return $('<div>').text(value ?? '').html();
    }

    $('#lineNoInvoice').on('change', updateInvoiceMode);

    $(document).on('click', '.btn-add-rma-line', function () {
        resetEditor();
        modal.show();
    });

    $('#lineInvoiceNumber').on('input', function () {
        selectedInvoiceLine = null;
        selectedInvoiceCustomerNumber = null;
        $('#lineSequence, #linePartNumber, #lineUnitPrice, #lineUnitCost').val('');
        $('#linePartNumber').prop('readonly', true);
        $('#lineUnitCost').prop('readonly', true);
        resultsBody.empty();
        $('#invoiceLineResultsContainer').addClass('d-none');
    });

    $.getJSON('/Request/GetReturnCodes')
        .done(function (codes) {
            codes.forEach(code => {
                $('<option>').val(code.value).text(code.label ? `${code.value} - ${code.label}` : code.value)
                    .appendTo('#lineReturnCode');
            });
        })
        .fail(function () {
            setMessage('Return codes could not be loaded. Try reopening the item editor.');
        });

    $('#btnLoadInvoiceLines').on('click', function () {
        const invoiceNumber = String($('#lineInvoiceNumber').val() || '').trim();
        const customerNumber = String($('#CustomerNumber').val() || '').trim();
        setMessage('');
        resultsBody.empty();

        if (!customerNumber) {
            setMessage('Select a customer before looking up invoice items.');
            return;
        }
        if (!invoiceNumber) {
            setMessage('Enter an invoice number.');
            return;
        }

        const button = $(this).prop('disabled', true).text('Searching...');
        $.getJSON('/Request/GetInvoiceLines', { customerNumber, invoiceNumber })
            .done(function (lines) {
                invoiceLines = lines || [];
                if (!invoiceLines.length) {
                    $('#invoiceLineResultsContainer').addClass('d-none');
                    setMessage('No invoice items were found for this customer and invoice.');
                    return;
                }

                invoiceLines.forEach((line, index) => {
                    const row = $('<tr>');
                    row.append($('<td>').text(line.sequence));
                    row.append($('<td>').text(line.partNumber));
                    row.append($('<td>').text(line.description || ''));
                    row.append($('<td>').text(Number(line.unitPrice).toFixed(2)));
                    row.append($('<td>').text(Number(line.unitCost).toFixed(2)));
                    row.append($('<td>').append($('<button type="button" class="btn btn-sm btn-primary">Select</button>').attr('data-invoice-line-index', index)));
                    resultsBody.append(row);
                });
                $('#invoiceLineResultsContainer').removeClass('d-none');
            })
            .fail(function (xhr) {
                setMessage(xhr.responseText || 'Unable to retrieve invoice items.');
            })
            .always(function () {
                button.prop('disabled', false).text('Find invoice items');
            });
    });

    $(document).on('click', '[data-invoice-line-index]', function () {
        selectedInvoiceLine = invoiceLines[Number($(this).attr('data-invoice-line-index'))];
        if (!selectedInvoiceLine) return;
        selectedInvoiceCustomerNumber = String($('#CustomerNumber').val() || '').trim();

        $('#lineSequence').val(selectedInvoiceLine.sequence);
        $('#linePartNumber').val(selectedInvoiceLine.partNumber).prop('readonly', true);
        $('#lineUnitPrice').val(selectedInvoiceLine.unitPrice);
        $('#lineUnitCost').val(selectedInvoiceLine.unitCost).prop('readonly', true);
        setMessage('');
    });

    function appendLine() {
        const tbody = $('.table-responsive table tbody').first();
        const index = tbody.find('tr.rma-line-row').length;
        const noInvoice = $('#lineNoInvoice').is(':checked');
        const invoice = noInvoice ? '' : String($('#lineInvoiceNumber').val() || '').trim();
        const sequence = noInvoice ? 0 : Number($('#lineSequence').val());
        const partNumber = String($('#linePartNumber').val() || '').trim();
        const quantity = Number($('#lineQuantity').val());
        const unitPrice = Number($('#lineUnitPrice').val());
        const unitCost = Number($('#lineUnitCost').val());
        const location = $('#lineBuiltLocation').val();
        const action = $('#lineAction').val();
        const returnCode = $('#lineReturnCode').val();
        const generateCar = $('#lineGenerateCar').is(':checked');
        const description = selectedInvoiceLine?.description || '';

        if (!noInvoice && !selectedInvoiceLine) {
            setMessage('Find and select an invoice item, or choose the no invoice option.');
            return;
        }
        if (!noInvoice && selectedInvoiceCustomerNumber !== String($('#CustomerNumber').val() || '').trim()) {
            setMessage('The customer changed. Search the invoice again for the current customer.');
            return;
        }
        if (!partNumber || !Number.isInteger(quantity) || quantity < 1 ||
            !Number.isFinite(unitPrice) || unitPrice < 0 || !Number.isFinite(unitCost) || unitCost < 0 ||
            !location || !action || !returnCode) {
            setMessage('Enter a part number, whole quantity of at least 1, nonnegative price and cost, build location, action, and return code.');
            return;
        }
        if (!noInvoice && (unitPrice < 0.01 || unitCost < 0.01)) {
            setMessage('For invoice items, price and cost must be greater than zero.');
            return;
        }
        if (!noInvoice && sequence <= 0) {
            setMessage('Select a valid invoice sequence.');
            return;
        }

        const row = `
            <tr class="rma-line-row">
                <td>${escapeHtml(invoice)}<input name="Lines[${index}].SelectedInvoice" type="hidden" value="${escapeHtml(invoice)}"></td>
                <td>${noInvoice ? '—' : sequence}<input name="Lines[${index}].SelectedInvoiceLineSequence" type="hidden" value="${sequence}"></td>
                <td>${escapeHtml(partNumber)}<input name="Lines[${index}].SelectedPartNumber" type="hidden" value="${escapeHtml(partNumber)}"><input name="Lines[${index}].Id" type="hidden" value="0"></td>
                <td>${escapeHtml(description)}</td>
                <td class="text-center"><input name="Lines[${index}].AuthorizedReturnQuantity" type="number" min="1" step="1" class="form-control form-control-sm text-center" value="${quantity}"></td>
                <td class="text-right">${new Intl.NumberFormat(undefined, { style: 'currency', currency: 'USD' }).format(unitPrice)}<input name="Lines[${index}].UnitPrice" type="hidden" value="${unitPrice}"></td>
                <td class="text-right">${new Intl.NumberFormat(undefined, { style: 'currency', currency: 'USD' }).format(quantity * unitPrice)}</td>
                <td>
                    <input name="Lines[${index}].UnitCost" type="hidden" value="${unitCost}">
                    <input name="Lines[${index}].SelectedAction" type="hidden" value="${escapeHtml(action)}">
                    <input name="Lines[${index}].SelectedBuiltLocation" type="hidden" value="${escapeHtml(location)}">
                    <input name="Lines[${index}].SelectedReturnCode" type="hidden" value="${escapeHtml(returnCode)}">
                    <input name="Lines[${index}].GenerateCar" type="hidden" value="${generateCar}">
                    <button type="button" class="btn btn-sm btn-outline-danger btn-remove-rma-line" title="Remove item" aria-label="Remove item"><i class="fas fa-trash"></i></button>
                </td>
            </tr>`;

        tbody.find('.empty-rma-lines').remove();
        tbody.append(row);
        window.reindexRmaLines();
        window.updateRmaLineTotal();
        modal.hide();
    }

    $('#btnSaveRmaLine').on('click', function () {
        const noInvoice = $('#lineNoInvoice').is(':checked');
        const partNumber = String($('#linePartNumber').val() || '').trim();
        if (!noInvoice) {
            appendLine();
            return;
        }
        if (!partNumber) {
            setMessage('Enter a part number for an item without an invoice.');
            return;
        }

        const button = $(this).prop('disabled', true).text('Checking part...');
        $.getJSON('/Request/ValidatePartNumber', { partNumber })
            .done(function (result) {
                if (!result.exists) {
                    setMessage('That part number was not found in ERP.');
                    return;
                }
                appendLine();
            })
            .fail(function (xhr) {
                setMessage(xhr.responseText || 'Unable to validate the part number.');
            })
            .always(function () {
                button.prop('disabled', false).text('Add item');
            });
    });
});
