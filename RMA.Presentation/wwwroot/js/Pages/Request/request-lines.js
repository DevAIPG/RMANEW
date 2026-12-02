$(function () {
    const tbody = $('.table-responsive table tbody').first();
    const totalValue = $('#totalRmaValue');

    function updateTotal() {
        let total = 0;
        tbody.find('tr').each(function () {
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
        tbody.find('tr').each(function (index) {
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

    $(document).on('click', '.btn-remove-rma-line', function () {
        $(this).closest('tr').remove();
        reindexRows();

        if (tbody.find('tr').length === 0) {
            tbody.append(`
                <tr class="empty-rma-lines">
                    <td colspan="8" class="text-center py-4 text-muted">No items have been added.</td>
                </tr>`);
        }

        updateTotal();
    });

    $(document).on('input change', '[name$=".AuthorizedReturnQuantity"]', updateTotal);
    updateTotal();
});
