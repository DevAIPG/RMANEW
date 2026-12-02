let customerTable;
let shippingAddressTable;

const customers = {};
const shippingAddressesById = {};

$(function () {

    customerTable = $('#customerTable').DataTable({
        processing: true,
        serverSide: true,
        scrollX: true,
        autoWidth: false,
        ordering: false,
        ajax: {
            url: '/Customer/GetCustomers',
            type: 'POST'
        },
        columns: [
            {
                data: 'customerNumber',
                orderable: false,
                render: renderCustomerNumber
            },
            {
                data: 'name',
                orderable: false
            }
        ]
    });
});

$(".btn-seacrh-customer").on("click", function () {

    customerTable.ajax.reload();

    bootstrap.Modal
        .getOrCreateInstance(document.getElementById('customerModal'))
        .show();
});

$(document).on('click', '.select-customer', function () {

    const customerNumber = $(this).data('customer-number');
    const customer = customers[customerNumber];

    if (!customer) {
        return;
    }

    loadCustomer(customer);

    const modal = bootstrap.Modal.getInstance(
        document.getElementById('customerModal')
    );

    if (modal) {
        modal.hide();
    }
});

$('#CustomerNumber').on('change', function () {

    const customerNumber = ($(this).val() || '').trim();

    if (!customerNumber) {

        $('#CustomerName').val('');

        clearShippingAddressFields();

        return;
    }

    const customer = customers[customerNumber];

    if (customer) {

        loadCustomer(customer);

        return;
    }

    $.ajax({
        url: '/Customer/Lookup',
        type: 'GET',
        data: {
            customerNumber: customerNumber
        },
        success: function (customer) {

            if (!customer) {

                showRmaFeedback('Customer not found.', 'Customer lookup');

                $('#CustomerName').val('');
                clearShippingAddressFields();

                return;
            }

            customers[customer.customerNumber] = customer;

            loadCustomer(customer);
        },
        error: function (xhr, status, error) {

            showRmaFeedback('Unable to retrieve customer information.', 'Customer lookup');
        }
    });
});

$(".btn-search-shipto").on("click", function () {

    const customerNumber = ($('#CustomerNumber').val() || '').trim();

    if (!customerNumber) {
        showRmaFeedback('Please select a customer first.', 'Ship to lookup');
        return;
    }

    const customer = customers[customerNumber];

    if (!customer) {
        return;
    }

    populateShippingAddressTable(customer.shippingAddressDtos || []);

    bootstrap.Modal
        .getOrCreateInstance(
            document.getElementById('shippingAddressModal')
        )
        .show();
});

$(document).on('click', '.select-shipping-address', function () {

    const addressId = $(this).data('address-id');
    const address = shippingAddressesById[addressId];

    if (!address) {
        return;
    }

    applyShippingAddress(address);

    const modal = bootstrap.Modal.getInstance(
        document.getElementById('shippingAddressModal')
    );

    if (modal) {
        modal.hide();
    }
});

function loadCustomer(customer) {

    $('#CustomerNumber').val(customer.customerNumber);
    $('#CustomerName').val(customer.name);

    const shippingAddresses = customer.shippingAddressDtos || [];

    populateShippingAddressTable(shippingAddresses);

    clearShippingAddressFields();

    if (shippingAddresses.length === 1) {

        applyShippingAddress(shippingAddresses[0]);
    }
    else if (shippingAddresses.length > 1) {

        bootstrap.Modal
            .getOrCreateInstance(
                document.getElementById('shippingAddressModal')
            )
            .show();
    }
}

function applyShippingAddress(address) {

    $('#SelectedShippingAddressId').val(address.id);
    $('#ShippingLocation').val(address.code);
    $('#ContactName').val(address.contactName);
    $('#Email').val(address.email);
    $('#SecondaryEmail').val(address.alternateEmail);
    $('#PhoneNumber').val(address.phoneNumber);
    $('#PhoneExtension').val(address.phoneExtension);
    $('#FaxNumber').val(address.faxNumber);
}

function renderCustomerNumber(data, type, row) {

    customers[row.customerNumber] = row;

    return `
        <span class="custom-link select-customer" data-customer-number="${row.customerNumber}">
            ${row.customerNumber}
        </span>`;
}

function populateShippingAddressTable(addresses) {

    const tbody = $('#shippingAddressTableBody');

    tbody.empty();

    Object.keys(shippingAddressesById).forEach(key => {
        delete shippingAddressesById[key];
    });

    addresses.forEach(address => {

        shippingAddressesById[address.id] = address;

        tbody.append(`
            <tr>
                <td>
                    <span class="custom-link select-shipping-address"
                          data-address-id="${address.id}">
                        ${address.id ?? ''}
                    </span>
                </td>
                <td>${address.contactName ?? ''}</td>
                <td>${address.code ?? ''}</td>
            </tr>
        `);
    });
}

function clearShippingAddressFields() {

    $('#SelectedShippingAddressId').val('');
    $('#ShippingLocation').val('');
    $('#ContactName').val('');
    $('#Email').val('');
    $('#SecondaryEmail').val('');
    $('#PhoneNumber').val('');
    $('#PhoneExtension').val('');
    $('#FaxNumber').val('');
}
