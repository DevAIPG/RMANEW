$(function () {
    const tbody = $('.table-responsive table tbody').first();
    const totalValue = $('#totalRmaValue');

    function updateTotal() {
        let total = 0;
        tbody.find('tr.rma-line-row').each(function () {
            const row = $(this);
            const quantity = Number(row.find('[name$=".AuthorizedReturnQuantity"]').val()) || 0;
            const unitPrice = Number(row.find('[name$=".UnitPrice"]').val()) || 0;
            const lineTotal = quantity * unitPrice;
            total += lineTotal;
            row.children().eq(6).text(new Intl.NumberFormat(undefined, { style: 'currency', currency: 'USD' }).format(lineTotal));
        });

        if (totalValue.length) {
            totalValue.text(new Intl.NumberFormat(undefined, { style: 'currency', currency: 'USD' }).format(total));
        }
    }

    function reindexRows() {
        tbody.find('tr.rma-line-row').each(function (index) {
            $(this).find('[name], [id]').each(function () {
                const element = $(this);
                ['name', 'id'].forEach(attribute => {
                    const value = element.attr(attribute);
                    if (value) {
                        element.attr(attribute, value.replace(/Lines\[\d+\]/g, `Lines[${index}]`));
                    }
                });
            });
        });
    }

    window.reindexRmaLines = reindexRows;
    window.updateRmaLineTotal = updateTotal;

    $(document).on('click', '.btn-remove-rma-line', function () {
        $(this).closest('tr.rma-line-row').remove();
        reindexRows();

        if (tbody.find('tr.rma-line-row').length === 0) {
            tbody.find('.empty-rma-lines').remove();
            tbody.append(`
                <tr class="empty-rma-lines">
                    <td colspan="8" class="text-center py-4 text-muted">
                        No items have been added.
                        <button type="button" class="btn btn-sm btn-primary btn-add-rma-line ml-2"><i class="fas fa-plus"></i> Add Item</button>
                    </td>
                </tr>`);
        }

        updateTotal();
    });

    $(document).on('input change', '[name$=".AuthorizedReturnQuantity"]', updateTotal);
    updateTotal();
});
