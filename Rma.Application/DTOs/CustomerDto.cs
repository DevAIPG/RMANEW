using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.DTOs
{
    public class CustomerDto
    {
        public int Id { get; set; }
        public string? CustomerNumber { get; set; }
        public string? Name { get; set; }
        public string? AlternativeEmail { get; set; }
        public List<CustomerShippingAddressDto> ShippingAddressDtos { get; set; } = [];
    }
}
