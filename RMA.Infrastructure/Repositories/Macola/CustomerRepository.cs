using Microsoft.EntityFrameworkCore;
using Rma.Application.DTOs;
using Rma.Application.Interfaces;
using Rma.Application.Models;
using RMA.Domain.Entities.M10;
using RMA.Domain.Entities.Macola;
using RMA.Infrastructure.Persistence.Macola;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Repositories.Macola
{
    internal class CustomerRepository(MacolaDbContext macolaDb) : ICustomerRepository
    {
        public async Task<DataTableResponse<CustomerDto>> GeAllAsync(int start, int length, string? search)
        {
            IQueryable<Customer> query = macolaDb.Customers
                .Include(sa => sa.ShippingAddresses)
                .AsNoTracking();

            var totalRecords = await query.CountAsync();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                var isIdSearch = int.TryParse(search, out var customerId);

                query = query.Where(c =>
                    (isIdSearch && c.Id == customerId) ||
                    EF.Functions.Like(c.Name ?? string.Empty, $"%{search}%") ||
                    EF.Functions.Like(c.CustomerNumber ?? string.Empty, $"%{search}%"));
            }

            var filteredRecords = await query.CountAsync();

            var dtos = await query
                .OrderBy(c => c.Name)
                .Skip(start)
                .Take(length)
                .Select(c => new CustomerDto
                {
                    Id = c.Id,
                    CustomerNumber = c.CustomerNumber.Trim(),
                    Name = c.Name.Trim(),
                    AlternativeEmail = c.Email,

                    ShippingAddressDtos = c.ShippingAddresses
                        .Select(sa => new CustomerShippingAddressDto
                        {
                            Id = sa.Id,
                            Code = sa.Code,
                            ContactName = sa.ContactName,
                            Email = sa.Email,
                            AlternateEmail = c.Email,
                            FaxNumber = sa.FaxNumber,
                            PhoneNumber = sa.PhoneNumber,
                            PhoneExtension = sa.PhoneExtension
                        })
                        .ToList()
                })
                .ToListAsync();

            return new DataTableResponse<CustomerDto>
            {
                RecordsTotal = totalRecords,
                RecordsFiltered = filteredRecords,
                Data = dtos
            };
        }

        public async Task<CustomerDto?> GetByCustomerNumber(string customerNumber)
        {
            customerNumber = customerNumber.Trim();

            return await macolaDb.Customers
                .AsNoTracking()
                .Where(c => c.CustomerNumber.Trim() == customerNumber)
                .Select(c => new CustomerDto
                {
                    Id = c.Id,
                    CustomerNumber = (c.CustomerNumber ?? string.Empty).Trim(),
                    Name = (c.Name ?? string.Empty).Trim(),
                    AlternativeEmail = c.Email,
                    ShippingAddressDtos = c.ShippingAddresses
                        .Select(sa => new CustomerShippingAddressDto
                        {
                            Id = sa.Id,
                            Code = sa.Code,
                            ContactName = sa.ContactName,
                            Email = sa.Email,
                            AlternateEmail = c.Email,
                            FaxNumber = sa.FaxNumber,
                            PhoneNumber = sa.PhoneNumber,
                            PhoneExtension = sa.PhoneExtension
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync();
        }
    }
}
