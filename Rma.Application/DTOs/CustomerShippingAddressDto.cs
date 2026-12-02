using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.DTOs
{
    public class CustomerShippingAddressDto
    {
        public int Id { get; set; }
        public string? Code { get; set; }
        public string? ContactName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? PhoneExtension { get; set; }
        public string? FaxNumber { get; set; }
        public string? Email { get; set; }
        public string? AlternateEmail { get; set; }
    }
}
