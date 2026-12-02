using Rma.Application.DTOs;
using Rma.Application.Models;
using RMA.Domain.Entities.M10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.Interfaces
{
    public interface IRmaRequestRepository
    {
        Task<string> CreateAsync(RmaRequest request);
        Task UpdateAsync(string requestNumber, RmaRequest changes);
        Task<RmaAttachmentDto?> GetAttachmentAsync(int attachmentId);
        Task<RmaRequestDto?> GetDetailsAsync(string requestNumber);
        public Task<DataTableResponse<RmaRequestOverviewDto>> GeAllAsync(int start, int length, string? search);
    }
}
