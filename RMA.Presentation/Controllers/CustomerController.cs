using Microsoft.AspNetCore.Mvc;
using Rma.Application.Interfaces;
using Rma.Application.Models;

namespace RMA.Presentation.Controllers
{
    public class CustomerController(ICustomerRepository customerRepository) : Controller
    {
        public async Task<IActionResult> GetCustomers([FromForm] DataTableRequest request)
        {
            try
            {
                var result = await customerRepository.GeAllAsync(
                    request.Start,
                    request.Length,
                    request.Search?.Value);

                result.Draw = request.Draw;

                return Json(result);
            }
            catch (Exception ex)
            {
                return Content(ex.ToString());
            }
        }
        
        public async Task<IActionResult> Lookup(string customerNumber)
        {
            try
            {
                var customer = await customerRepository
                    .GetByCustomerNumber(customerNumber);

                if (customer == null)
                {
                    return NotFound();
                }

                return Json(customer);
            }
            catch (Exception ex)
            {
                return Content(ex.ToString());
            }
        }
    }
}
