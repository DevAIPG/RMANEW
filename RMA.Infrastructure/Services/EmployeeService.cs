using Microsoft.AspNetCore.Http;
using Rma.Application.Interfaces;
using RMA.Domain.Entities.M10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Services
{
    internal class EmployeeService(IEmployeeRepository employeeRepository, IHttpContextAccessor httpContextAccessor) : IEmployeeService
    {
        public async Task<Employee?> GetByUserNameAsync(string userName)
        {
            if (string.IsNullOrWhiteSpace(userName))
                return null;

            userName = NormalizeUserName(userName);

            return await employeeRepository.GetByUserNameAsync(userName);
        }

        public async Task<Employee?> GetCurrentEmployeeAsync()
        {
            string? userName = httpContextAccessor.HttpContext?.User?.Identity?.Name;

            if (string.IsNullOrWhiteSpace(userName))
                return null;

            return await GetByUserNameAsync(userName);
        }
        private static string NormalizeUserName(string userName)
        {
            if (userName.Contains('\\'))
            {
                userName = userName.Split('\\').Last();
            }

            return userName.Trim();
        }
    }
}
