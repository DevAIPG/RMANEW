using Rma.Application.DTOs;
using Rma.Application.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.Interfaces
{
    public interface ICustomerRepository
    {
        public Task<DataTableResponse<CustomerDto>> GeAllAsync(int start, int length, string? search);
        public Task<CustomerDto?> GetByCustomerNumber(string customerNumber);
    }
}
