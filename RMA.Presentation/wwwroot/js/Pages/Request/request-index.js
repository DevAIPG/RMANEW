const RmaDisplayStatus = {
    Draft: 0,
    Pending: 1,
    Approved: 2,
    Rejected: 3,
    Remarked: 4,
    Canceled: 5
};

const OrderGenerationStatus = {
    None: 0,
    AwaitingMaterial: 1,
    Available: 2,
    Generated: 3
};

const previewableExtensions = [
    '.pdf',
    '.jpg',
    '.jpeg',
    '.png',
    '.gif'
];

const StatusDisplay = {
    [RmaDisplayStatus.Draft]: { text: 'Draft', badgeClass: 'bg-info' },
    [RmaDisplayStatus.Pending]: { text: 'Pending', badgeClass: 'bg-warning' },
    [RmaDisplayStatus.Approved]: { text: 'Approved', badgeClass: 'bg-success' },
    [RmaDisplayStatus.Rejected]: { text: 'Rejected', badgeClass: 'bg-danger' },
    [RmaDisplayStatus.Remarked]: { text: 'Remarked', badgeClass: 'bg-secondary' },
    [RmaDisplayStatus.Canceled]: { text: 'Canceled', badgeClass: 'bg-dark' }
};

$(function () {
    $('#requestsTable').DataTable({
        processing: true,
        serverSide: true,
        scrollX: true,
        autoWidth: false,
        ordering: false,
        fixedColumns: {
            leftColumns: 3
        },
        ajax: {
            url: '/Request/GetRequests',
            type: 'POST',
        },
        columnDefs: [
            { targets: 0, width: '75px' },   // Blank column
            { targets: 1, width: '80px' },   // Request #
            { targets: 2, width: '80px' },   // RMA #
            { targets: 3, width: '150px' },  // Requester
            { targets: 4, width: '120px' },  // Request Date
            { targets: 5, width: '140px' },  // Status
            { targets: 6, width: '160px' },  // Customer
            { targets: 7, width: '120px' },  // Type
            { targets: 8, width: '200px' },  // Part #
            { targets: 9, width: '80px' },   // Quantity
            { targets: 10, width: '150px' },  // Description
            { targets: 11, width: '120px' }, // Total Value
            { targets: 12, width: '120px' }, // Build Location
            { targets: 13, width: '150px' }  // Approver
        ],
        columns: [
            {
                data: null,
                orderable: false,
                searchable: false,
                defaultContent: '',
                render: renderActions
            },
            {
                data: 'requestId',
                orderable: false,
            },
            {
                data: 'rmaId',
                orderable: false,
            },
            {
                data: 'customerServiceRepName',
                orderable: false,
                render: truncateRender
            },
            { data: 'requestDate' },
            {
                data: 'status',
                orderable: false,
                render: renderStatus
            },
            {
                data: 'customerName',
                orderable: false,
                render: truncateRender
            },
            {
                data: 'requestType',
                orderable: false,
                render: truncateRender
            },
            {
                data: 'partNumber',
                orderable: false,
                render: renderPartNumber
            },
            {
                data: 'quantity',
                orderable: false,
                className: 'dt-body-right',
                render: $.fn.dataTable.render.number(',')
            },
            {
                data: 'description',
                orderable: false,
                render: truncateRender
            },
            {
                data: 'totalRmaValue',
                orderable: false,
                className: 'dt-body-right',
                render: function (data) {
                    return '$' + Number(data).toLocaleString(undefined, {
                        minimumFractionDigits: 2,
                        maximumFractionDigits: 2
                    });
                }
            },
            {
                data: 'buildLocation',
                orderable: false,
            },
            {
                data: 'approver',
                orderable: false,
                render: truncateRender
            }
        ]
    });
});
function truncateRender(data) {
    if (!data)
        return '';

    return `
        <span title="${data}" style=" display:block; overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">
            ${data}
        </span>
    `;
}
function renderActions(data, type, row) {
    const isCanceled = row.status === RmaDisplayStatus.Canceled;

    const primaryButton = row.canEdit
        ? `
            <button type="button"
                    class="btn btn-light action-button edit-request" title="Edit RMA" data-request='${row.requestId}'>
                <i class="fas fa-edit"></i>
            </button>
        `
        : `
            <button type="button" class="btn btn-light action-button view-request" title="View RMA" data-request='${row.requestId}'>
                <i class="fas fa-eye"></i>
            </button>
        `;

    const recallButton = row.canRecall ? `
        <button type="button"
                class="btn btn-warning action-button recall-request"
                title="Recall for Changes">
            <i class="fas fa-undo"></i>
        </button>
    ` : '';

    const cancelButton = row.canCancel ? `
        <button type="button"
                class="btn btn-danger action-button cancel-request"
                title="Cancel Request">
            <i class="fas fa-times-circle"></i>
        </button>
    ` : '';

    const canceledButton = `
        <button type="button"
                class="btn btn-light text-danger action-button"
                disabled
                title="Canceled">
            <i class="fas fa-ban"></i>
        </button>
    `;

    const downloadRmaButton = row.rmaId ? `
        <button type="button"
                class="btn btn-outline-primary action-button download-rma"
                title="Download RMA File">
            <i class="fas fa-file-download"></i>
        </button>
    ` : '';

    let orderButton = '';

    switch (row.orderStatus) {

        case OrderGenerationStatus.Generated:
            orderButton = `
            <button type="button"
                    class="btn btn-success action-button view-order"
                    title="Order #${row.orderNumber}">
                <i class="fas fa-clipboard-check"></i>
            </button>
        `;
            break;

        case OrderGenerationStatus.Available:
            orderButton = `
            <button type="button"
                    class="btn btn-primary action-button generate-order"
                    title="Generate Order">
                <i class="fas fa-file-invoice"></i>
            </button>
        `;
            break;

        case OrderGenerationStatus.AwaitingMaterial:
            orderButton = `
            <button type="button"
                    class="btn btn-warning action-button"
                    disabled
                    title="Awaiting Returned Products">
                <i class="fas fa-truck"></i>
            </button>
        `;
            break;

        case OrderGenerationStatus.None:
        default:
            orderButton = '';
            break;
    }

    if (isCanceled) {
        return `
            ${primaryButton}
            ${canceledButton}
        `;
    }

    return `
        <div class="action-buttons">
            ${primaryButton}
            ${recallButton}
            ${cancelButton}
            ${orderButton}
            ${downloadRmaButton}
        </div>
    `;
}
function renderStatus(data, type, row) {
    const status = StatusDisplay[data] ?? {
        text: 'Unknown',
        badgeClass: 'bg-secondary'
    };

    if (data === RmaDisplayStatus.Approved) {

        const approvedDate = row.approvedDate
            ? new Date(row.approvedDate).toLocaleString()
            : '';

        return `
            <span class="badge rounded-pill ${status.badgeClass} text-white"
                  data-bs-toggle="tooltip"
                  title="Approved on ${approvedDate}">
                ${status.text}
            </span>
        `;
    }

    return `
        <span class="badge rounded-pill ${status.badgeClass} text-white">
            ${status.text}
        </span>
    `;
}
function renderPartNumber(data, type, row) {
    if (!data)
        return '';

    const parts = data
        .split(';')
        .map(x => x.trim())
        .filter(x => x);

    if (parts.length === 1)
        return parts[0];

    return `
        <span class="part-number-link" data-lines='${JSON.stringify(row.lines)}'>
            ${row.lines[0].partNumber}
            <span class="badge rounded-pill bg-primary text-white ms-2">
                +${row.lines.length - 1}
            </span>
        </span>
    `;
}

$(document).on('click', '.view-request', function (e) {
    e.preventDefault();

    const requestNumber = $(this).data('request');

    $('#viewRmaRequestModal .modal-title').text(`RMA Request #${requestNumber}`);

    $.get(`/Request/OverviewModal?requestNumber=${requestNumber}`, function (html) {
        $('#viewRmaRequestModal .modal-body').html(html);

        const modal = new bootstrap.Modal(document.getElementById('viewRmaRequestModal'));

        modal.show();
    });
});
$(document).on('click', '.part-number-link', function (e) {
    e.preventDefault();

    const lines = $(this).data('lines');

    const body = $('#partNumbersTableBody');

    body.empty();

    lines.forEach(line => {

        body.append(`
            <tr>
                <td>${line.partNumber}</td>
                <td class="text-end">${line.quantity}</td>
            </tr>
        `);
    });


    const modal = new bootstrap.Modal(document.getElementById('partNumbersModal'));

    modal.show();
});
$(document).on('click', '.attachment-item', function () {
    console.log('clicked');

    const fileId = $(this).data('file-id');
    const fileName = $(this).data('file-name').toLowerCase();
    const shouldPreview = previewableExtensions.some(ext => fileName.endsWith(ext));

    if (shouldPreview) {
        window.open(`/Request/OpenAttachment?id=${fileId}`, '_blank');
    } else {
        window.location.href =
            `/Request/DownloadAttachment?id=${fileId}`;
    }
});
$(document).on('click', '.edit-request', function () {
    const requestNumber = $(this).data('request');

    window.location.href = `/Request/Edit?requestNumber=${requestNumber}`;
});