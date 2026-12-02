using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rma.Application.Interfaces;
using RMA.Infrastructure.Persistence.Macola;
using RMA.Infrastructure.Persistence.Macola10;
using RMA.Infrastructure.Repositories.Macola;
using RMA.Infrastructure.Repositories.Macola10;
using RMA.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddPersistence(configuration);
            services.AddRepositories();
            services.AddServices();

            return services;
        }

        private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<MacolaDbContext>(options => options.UseSqlServer(configuration.GetConnectionString("ConnectionMacola")));
            services.AddDbContext<Macola10DbContext>(options => options.UseSqlServer(configuration.GetConnectionString("ConnectionM10")));

            return services;
        }
        private static IServiceCollection AddRepositories(this IServiceCollection services)
        {
            //Macola Repositories
            services.AddScoped<ICustomerRepository, CustomerRepository>();
            //Macola10 Repositories
            services.AddScoped<IEmployeeRepository, EmployeeRepository>();
            services.AddScoped<IRmaRequestRepository, RmaRequestRepository>();

            return services;
        }
        public static IServiceCollection AddServices(this IServiceCollection services)
        {
            services.AddScoped<IEmployeeService, EmployeeService>();
            services.AddScoped<IRmaRequestRules, RmaRequestRules>();
            services.AddScoped<IRmaApprovalRoutingService, RmaApprovalRoutingService>();

            return services;
        }
    }
}
