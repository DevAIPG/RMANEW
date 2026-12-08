using AIO.MailDispatch.Models;
using Amphenol.RMA.AccesoDatos.Data;
using Amphenol.RMA.AccesoDatos.Data.Repository;
using Amphenol.RMA.Extensions;
using Amphenol.RMA.Models;
using Amphenol.RMA.Models.Constants;
using Amphenol.RMA.Models.Enumerations;
using Amphenol.RMA.Models.ModelsM10;
using Amphenol.RMA.Models.ViewModels;
using Amphenol.RMA.Services.Email;
using Amphenol.RMA.Services.Tracking;
using Amphenol.RMA.Models.Services.Tracking;
using Amphenol.RMA.Services.Email.Templates;
using Amphenol.RMA.Services.Reports;
using Amphenol.RMA.Utilidades;
using Amphenol.RMA.ViewModels;
using AspNetCoreGeneratedDocument;
using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Wordprocessing;
using Hangfire;
using Humanizer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Office.Interop.Excel;
using Newtonsoft.Json;
using OfficeOpenXml;
using OfficeOpenXml.Table;
using Org.BouncyCastle.Ocsp;
using SpreadsheetLight;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TableStyles = OfficeOpenXml.Table.TableStyles;

namespace Amphenol.RMA.Controllers
{

    public interface IHangFireServices
    {
        Task ScheduleJob3();
        Task ScheduleJob2();
        Task ScheduleJob();
    }
    [Area("Client")]
    [Authorize]

    public class RmaController : Controller
    {

        private readonly IContenedorTrabajo _contenedorTrabajo;
        private readonly DbContextM10 _m10Db;
        private readonly DbContext500 _500Db;
        private readonly IWebHostEnvironment _hostingEnvironment;
        private readonly IConfiguration _configuration;
        private readonly IEmailService _emailService;
        private readonly ILogger<RmaController> _logger;
        private readonly IEmailTemplateRenderer _templateRenderer;
        const string rootE = @"E:\CSFiles\documents";
        private const string ApprovalStateChangedMessage = "This request status changed before your decision was processed. Refresh the approval list and check its current status.";
        //const string rootEC = @"E:\CSFiles\";
        private readonly ReportService _reportService;
        private readonly ITrackingService _trackingService;

        private Approver _autoApprover = new()
        {
            Id = -4,
            Name = "System"
        };

        private readonly IHttpContextAccessor _httpContextAccessor;


        public RmaController(IConfiguration configuration, IContenedorTrabajo contenedorTrabajo, DbContextM10 m10Db,
                             DbContext500 db500, IWebHostEnvironment hostingEnvironmen,
                             IHttpContextAccessor httpContextAccessor, IEmailService emailService,
                             ReportService reportService,
                             ILogger<RmaController> logger,
                             ITrackingService trackingService)
        {
            _contenedorTrabajo = contenedorTrabajo;
            _m10Db = m10Db;
            _500Db = db500;
            _configuration = configuration;
            _hostingEnvironment = hostingEnvironmen;
            Configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
            _emailService = emailService;
            _logger = logger;
            _reportService = reportService;
            _trackingService = trackingService;
        }
        public IConfiguration Configuration { get; }
        private int GetAssignedRoleEmployeeNumber(string roleTitle) =>
            new RmaApprovalRouting(_m10Db).GetApprover(roleTitle).Id;
        private bool HasItBypassRole(string? employeeId) =>
            int.TryParse(employeeId, out var id)
            && new RmaApprovalRouting(_m10Db).HasActiveRoleAssignment(id, RmaRoles.IT);
        private sealed class ApprovalStateChangedException : InvalidOperationException
        {
            public ApprovalStateChangedException() : base(ApprovalStateChangedMessage)
            {
            }
        }
        private RmaApprovalLock LockEditableRequest(int requestId)
        {
            var requestLock = new RmaApprovalLock(_m10Db, requestId);
            try
            {
                var request = _m10Db.CSEXSW_Rma.AsNoTracking().FirstOrDefault(x => x.Id == requestId);
                RmaApprovalGuard.EnsureEditable(request);
                var username = User.Identity?.Name?.Split('\\').LastOrDefault();
                var userId = string.IsNullOrWhiteSpace(username)
                    ? null : _contenedorTrabajo.csexsw_dibujo.usuario(username);
                if (!int.TryParse(userId, out var requesterId) || request.res_id != requesterId)
                    throw new InvalidOperationException("Only the requester can edit this RMA.");
                return requestLock;
            }
            catch
            {
                requestLock.Dispose();
                throw;
            }
        }

        private RmaApprovalLock LockWithdrawableRequest(int requestId)
        {
            var requestLock = new RmaApprovalLock(_m10Db, requestId);
            try
            {
                var request = _m10Db.CSEXSW_Rma.AsNoTracking().FirstOrDefault(x => x.Id == requestId);
                if (request == null || !RmaWithdrawalPolicy.CanWithdraw(request.Status, request.Sumbit, request.turno))
                    throw new InvalidOperationException("This request can no longer be withdrawn because it is not awaiting approval or already has an ERP RMA number.");

                var username = User.Identity?.Name?.Split('\\').LastOrDefault();
                var userId = string.IsNullOrWhiteSpace(username)
                    ? null : _contenedorTrabajo.csexsw_dibujo.usuario(username);
                if (!int.TryParse(userId, out var requesterId) || request.res_id != requesterId)
                    throw new InvalidOperationException("Only the requester can withdraw this RMA.");
                return requestLock;
            }
            catch
            {
                requestLock.Dispose();
                throw;
            }
        }

        private RmaApprovalLock LockCancelableRequest(int requestId)
        {
            var requestLock = new RmaApprovalLock(_m10Db, requestId);
            try
            {
                var request = _m10Db.CSEXSW_Rma.AsNoTracking().FirstOrDefault(x => x.Id == requestId);
                if (request == null || !RmaWithdrawalPolicy.CanCancel(request.Status, request.turno))
                    throw new InvalidOperationException("This request can no longer be canceled because it already has an ERP RMA number or is final.");

                var username = User.Identity?.Name?.Split('\\').LastOrDefault();
                var userId = string.IsNullOrWhiteSpace(username)
                    ? null : _contenedorTrabajo.csexsw_dibujo.usuario(username);
                var canCancelAnyRequest = RmaWithdrawalPolicy.CanCancelAnyRequest(
                    username, userId, GetAssignedRoleEmployeeNumber(RmaRoles.CustomerServiceManager),
                    HasItBypassRole(userId), GetAssignedRoleEmployeeNumber(RmaRoles.CustomerServiceSupervisor));
                if ((!int.TryParse(userId, out var requesterId) || request.res_id != requesterId)
                    && !canCancelAnyRequest)
                    throw new InvalidOperationException("Only the requester, Customer Service manager or supervisor, or an authorized approval administrator can cancel this RMA.");

                return requestLock;
            }
            catch
            {
                requestLock.Dispose();
                throw;
            }
        }

        private RmaApprovalLock LockPendingApproval(int requestId)
        {
            var requestLock = new RmaApprovalLock(_m10Db, requestId);
            try
            {
                var request = _m10Db.CSEXSW_Rma.AsNoTracking().FirstOrDefault(x => x.Id == requestId);
                if (request == null || !string.IsNullOrWhiteSpace(request.turno)
                    || request.Status != RmaRequestStatus.Pending.ToDisplayString()
                    || (request.Sumbit != RmaSubmitStatus.Submitted.ToDisplayString()
                        && request.Sumbit != RmaSubmitStatus.CsReviewRequired.ToDisplayString()))
                    throw new ApprovalStateChangedException();
                var username = User.Identity?.Name?.Split('\\').LastOrDefault();
                var userId = string.IsNullOrWhiteSpace(username)
                    ? null : _contenedorTrabajo.csexsw_dibujo.usuario(username);
                var bypass = HasItBypassRole(userId);
                if (!int.TryParse(userId, out var approverId)
                    || (request.res_id_approver != approverId && !bypass))
                    throw new InvalidOperationException("Only the assigned approver can return or reject this request.");
                return requestLock;
            }
            catch
            {
                requestLock.Dispose();
                throw;
            }
        }

        public async Task crearcar(csexsw_car objDesdeDbt, int idCAR)
        {

            await _contenedorTrabajo.csexsw_car.crearcar(objDesdeDbt, idCAR);
        }

        public async Task ScheduleJob2(string mail1, string mail2, string mail3, string mail4, string mail5, string mail6, string mailp, string rmarequest)
        {

            //await _contenedorTrabajo.CSEXSW_Rma.SendMailAsync2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rmarequest);
        }
        public async Task ScheduleJob(string mail1, string mail2, string mail3, string mail4, string mail5, string mail6, string mailp, string rmarequest)
        {
            //await _contenedorTrabajo.CSEXSW_Rma.SendMail(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rmarequest);

        }
        public async Task ScheduleJob3(string mail1, string mail2, string mail3, string mail4, string mail5, string mail6, string mailp, string rmarequest)
        {
            //await _contenedorTrabajo.CSEXSW_Rma.SendMailAsync3(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rmarequest);

        }
        [HttpGet]
        public IActionResult approvers()
        {

            string QM = _m10Db.CSEXSW_Approver.Where(a => a.Rango == "QM").Select(a => a.Approver).FirstOrDefault();
            string QD = _m10Db.CSEXSW_Approver.Where(a => a.Rango == "QD").Select(a => a.Approver).FirstOrDefault();
            string GM = _m10Db.CSEXSW_Approver.Where(a => a.Rango == "GM").Select(a => a.Approver).FirstOrDefault();

            ViewData["QM"] = new SelectList(_m10Db.humres, "fullname", "fullname", QM);
            ViewData["QD"] = new SelectList(_m10Db.humres, "fullname", "fullname", QD);
            ViewData["GM"] = new SelectList(_m10Db.humres, "fullname", "fullname", GM);




            ViewBag.mail1 = _m10Db.humres.Where(a => a.fullname == QM).Select(a => a.mail).FirstOrDefault();
            ViewBag.mail2 = _m10Db.humres.Where(a => a.fullname == QD).Select(a => a.mail).FirstOrDefault();
            ViewBag.mail3 = _m10Db.humres.Where(a => a.fullname == GM).Select(a => a.mail).FirstOrDefault();


            string Dee = _m10Db.CSEXSW_Approver.Where(a => a.Rango == "Dee").Select(a => a.Approver).FirstOrDefault();
            string Controller = _m10Db.CSEXSW_Approver.Where(a => a.Rango == "Controller").Select(a => a.Approver).FirstOrDefault();
            string CSM = _m10Db.CSEXSW_Approver.Where(a => a.Rango == "CSM ").Select(a => a.Approver).FirstOrDefault();

            ViewData["Dee"] = new SelectList(_m10Db.humres, "fullname", "fullname", Dee);
            ViewData["Controller"] = new SelectList(_m10Db.humres, "fullname", "fullname", Controller);
            ViewData["CSM"] = new SelectList(_m10Db.humres, "fullname", "fullname", CSM);




            ViewBag.mail4 = _m10Db.humres.Where(a => a.fullname == Dee).Select(a => a.mail).FirstOrDefault();
            ViewBag.mail5 = _m10Db.humres.Where(a => a.fullname == Controller).Select(a => a.mail).FirstOrDefault();
            ViewBag.mail6 = _m10Db.humres.Where(a => a.fullname == CSM).Select(a => a.mail).FirstOrDefault();


            return View();
        }
        [HttpPost]
        public async Task<IActionResult> DoneRemark(int id)
        {
            using var requestLock = LockEditableRequest(id);
            var rma = _m10Db.CSEXSW_Rma
                .FirstOrDefault(x => x.Id == id);

            if (rma == null) return NotFound();
            _m10Db.Entry(rma).Reload();

            var approver = RouteStoredSubmission(rma);
            _m10Db.SaveChanges();
            await NotifySubmittedApproval(rma, approver);

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Withdraw(int requestId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["ErrorMessage"] = "Enter a reason before withdrawing the request.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                using var requestLock = LockWithdrawableRequest(requestId);
                var rma = await _m10Db.CSEXSW_Rma.FirstOrDefaultAsync(x => x.Id == requestId);
                if (rma == null)
                {
                    return NotFound();
                }

                var requesterName = _m10Db.humres
                    .Where(x => x.res_id == rma.res_id)
                    .Select(x => x.fullname)
                    .FirstOrDefault() ?? rma.Preparado ?? "Requester";
                var withdrawalComment = $" • {requesterName} [Withdrawn for changes] {DateTime.Now:MM/dd/yyyy hh:mm tt}{Environment.NewLine}-{reason.Trim()}";

                rma.Comment = string.IsNullOrWhiteSpace(rma.Comment)
                    ? withdrawalComment
                    : $"{rma.Comment}{Environment.NewLine}{Environment.NewLine}{withdrawalComment}";
                rma.Status = RmaRequestStatus.Pending.ToDisplayString();
                rma.Sumbit = RmaSubmitStatus.NotSubmitted.ToDisplayString();
                rma.Approver = string.Empty;
                rma.res_id_approver = 0;
                rma.date_approved = null;

                await _m10Db.SaveChangesAsync();
                TempData["SuccessMessage"] = $"RMA request {rma.Rmarequest?.Trim()} was withdrawn. You can now edit and re-submit it.";
            }
            catch (InvalidOperationException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int requestId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["ErrorMessage"] = "Enter a reason before canceling the request.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                using var requestLock = LockCancelableRequest(requestId);
                var rma = await _m10Db.CSEXSW_Rma.FirstOrDefaultAsync(x => x.Id == requestId);
                if (rma == null)
                {
                    return NotFound();
                }

                var canceledBy = User.Identity?.Name?.Split('\\').LastOrDefault() ?? "Requester";
                var cancellationComment = $" • {canceledBy} [Canceled] {DateTime.Now:MM/dd/yyyy hh:mm tt}{Environment.NewLine}-{reason.Trim()}";
                rma.Comment = string.IsNullOrWhiteSpace(rma.Comment)
                    ? cancellationComment
                    : $"{rma.Comment}{Environment.NewLine}{Environment.NewLine}{cancellationComment}";
                rma.Status = RmaRequestStatus.Canceled.ToDisplayString();
                rma.Sumbit = RmaSubmitStatus.NotSubmitted.ToDisplayString();
                rma.Approver = string.Empty;
                rma.res_id_approver = 0;
                rma.date_approved = null;

                await _m10Db.SaveChangesAsync();
                TempData["SuccessMessage"] = $"RMA request {rma.Rmarequest?.Trim()} was canceled. It cannot be edited or submitted.";
            }
            catch (InvalidOperationException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public IActionResult Remark(string commentrema, int idrema)
        {
            try
            {
                using var requestLock = LockPendingApproval(idrema);
                _contenedorTrabajo.CSEXSW_Rma.UpdateRema(idrema, commentrema);
            }
            catch (ApprovalStateChangedException)
            {
                TempData["GlobalNoticeMessage"] = ApprovalStateChangedMessage;
            }

            return RedirectToAction(nameof(Control));
        }


        private bool CanGenerateOrderForRequest(CSEXSW_Rma request) =>
            CanGenerateOrderForRequest(request.res_id);

        private bool CanGenerateOrderForRequest(int requesterId)
        {
            var username = User.Identity?.Name?.Split('\\').LastOrDefault()?.Trim();
            var employeeId = string.IsNullOrWhiteSpace(username)
                ? null : _contenedorTrabajo.csexsw_dibujo.usuario(username);
            if (string.IsNullOrWhiteSpace(username) || !int.TryParse(employeeId, out var currentEmployeeId) || currentEmployeeId <= 0)
                return false;

            if (requesterId == currentEmployeeId) return true;

            var routing = new RmaApprovalRouting(_m10Db);
            return routing.HasActiveRoleAssignment(currentEmployeeId, RmaRoles.CustomerServiceManager)
                || routing.HasActiveRoleAssignment(currentEmployeeId, RmaRoles.CustomerServiceSupervisor)
                || routing.HasActiveRoleAssignment(currentEmployeeId, RmaRoles.IT);
        }
        [HttpGet]
        public async Task<IActionResult> RMA_IdTo_OrderCreate(string id)
        {

            if (!int.TryParse(id, out var rmaId))
            {
                return BadRequest("Invalid ID");
            }

            try
            {
                var rma = _m10Db.CSEXSW_Rma.FirstOrDefault(s => s.Id == rmaId);
                if (rma == null)
                    return NotFound($"RMA with id {id} not found");

                if (!CanGenerateOrderForRequest(rma))
                    return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Only the requester, Customer Service manager or supervisor, or an IT user can generate this order." });
                if (!await IsOrderGenerationReadyAsync(rma))
                    return Conflict(new { success = false, message = "This RMA is not ready for order generation. Confirm all returned quantities have been received." });
                if (await _500Db.OEORDHDR_SQL.AsNoTracking().AnyAsync(x => x.RmaNo.Trim() == rma.turno.Trim()))
                    return Conflict(new { success = false, message = "An order has already been generated for this RMA." });

                var humres = _m10Db.humres.FirstOrDefault(s => s.res_id == rma.res_id);
                if (humres == null)
                    return NotFound("User not found for given RMA");

                var idProcess = _m10Db.csexsw_coustumer.Where(s => s.RmaId == rmaId).Count();


                var createOrder = new CreateOrder
                {
                    rmaNo = rma.turno,
                    orderDate = DateTime.Now.ToString("yyyy-MM-dd"),
                    previewOnly = false
                };

                return Ok(createOrder);
            }
            catch (Exception ex)
            {
                // log ex here
                return StatusCode(500, "An error occurred while processing the request.");
            }

        }

        [HttpPost]
        public async Task<IActionResult> CreateOrderpost([FromBody] CreateOrder request)
        {
            var username = User.Identity?.Name?.Split('\\').LastOrDefault()?.Trim();

            try
            {
                if (request == null || string.IsNullOrWhiteSpace(request.rmaNo))
                    return BadRequest(new { success = false, message = "An RMA number is required." });

                var requestedRmaNumber = request.rmaNo.Trim();
                var rma = await _m10Db.CSEXSW_Rma.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.turno != null && r.turno.Trim() == requestedRmaNumber);
                if (rma == null)
                    return NotFound(new { success = false, message = "RMA request not found." });
                if (!CanGenerateOrderForRequest(rma))
                    return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Only the requester, Customer Service manager or supervisor, or an IT user can generate this order." });
                if (!await IsOrderGenerationReadyAsync(rma))
                    return Conflict(new { success = false, message = "This RMA is not ready for order generation. Confirm all returned quantities have been received." });
                if (await _500Db.OEORDHDR_SQL.AsNoTracking().AnyAsync(x => x.RmaNo.Trim() == rma.turno.Trim()))
                    return Conflict(new { success = false, message = "An order has already been generated for this RMA." });

                using var conn = _500Db.Database.GetDbConnection();
                await conn.OpenAsync();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "dbo.usp_RMA_CreateReplacementOrder";
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@RMA_NO", request.rmaNo));
                cmd.Parameters.Add(new SqlParameter("@NewOrderType", "O"));
                cmd.Parameters.Add(new SqlParameter("@UserName", username));
                cmd.Parameters.Add(new SqlParameter("@ProcessAllLines", 1));

                string newOrderNumber = null;

                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    if (await reader.ReadAsync() && reader["Status"]?.ToString() == "SUCCESS")
                    {
                        newOrderNumber = reader["NewOrderNumber"]?.ToString();
                    }
                }

                if (string.IsNullOrEmpty(newOrderNumber))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Order creation failed."
                    });
                }

                var rmaNo = request.rmaNo.Trim().PadLeft(8, ' ');
                var paddedOrderNumber = newOrderNumber.Trim().PadLeft(8, ' ');

                var comments = await _500Db.OELINCMT_SQL
                    .AsNoTracking()
                    .Where(c => c.OrdType == "R" && c.OrdNo == rmaNo)
                    .OrderBy(c => c.LineSeqNo)
                    .ThenBy(c => c.CmtSeqNo)
                    .ToListAsync();

                if (comments.Any())
                {
                    var commentsToInsert = comments.Select(c => new Oelincmt_sql
                    {
                        OrdType = "O",
                        OrdNo = paddedOrderNumber,
                        LineSeqNo = c.LineSeqNo,
                        LvlNo = c.LvlNo,
                        CmtType = c.CmtType,
                        CmtSeqNo = c.CmtSeqNo,
                        Cmt = c.Cmt,
                        CmtDocType = c.CmtDocType,
                        Extra1 = c.Extra1,
                        Extra2 = c.Extra2,
                        Extra3 = c.Extra3,
                        Extra4 = c.Extra4,
                        Extra5 = c.Extra5,
                        Extra6 = c.Extra6,
                        Extra7 = c.Extra7,
                        Extra8 = c.Extra8,
                        Extra9 = c.Extra9,
                        Extra10 = c.Extra10,
                        Extra11 = c.Extra11,
                        Extra12 = c.Extra12,
                        Extra13 = c.Extra13,
                        Extra14 = c.Extra14,
                        Extra15 = c.Extra15,
                        IsExt = c.IsExt,
                        Filler0001 = c.Filler0001
                    }).ToList();

                    _500Db.OELINCMT_SQL.AddRange(commentsToInsert);

                    await _500Db.SaveChangesAsync();
                }
                return Ok(new { success = true, message = $"Order #<b>{newOrderNumber}</b> created successfully." });
            }
            catch (Exception)
            {
                return BadRequest(new { success = false, message = "An unexpected error occurred while creating the order." });
            }
        }

        [HttpPost]
        public IActionResult Importexcel()
        {
            string rutaPrincipal = _hostingEnvironment.WebRootPath;
            var archivos = HttpContext.Request.Form.Files;

            if (archivos.Count() > 0)
            {
                if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\")))
                {

                    Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\"));

                }
                ArrayList objs = new ArrayList();

                //Editamos imagen
                for (int i = 0; i < archivos.Count(); i++)
                {

                    string nombreArchivo = Path.GetFileName(archivos[i].FileName);
                    var subidas = Path.Combine(rutaPrincipal, @"documents\");

                    //subimos nuevamente el archivo
                    using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
                    {
                        archivos[i].CopyTo(fileStreams);

                    }


                    SLDocument sl = new SLDocument(@"wwwroot\documents\" + nombreArchivo.Trim() + "");
                    SLWorksheetStatistics propiedades = sl.GetWorksheetStatistics();
                    int ultimaFila = propiedades.EndRowIndex;


                    for (int x = 2; x <= ultimaFila; x++)
                    {
                        string invoice = sl.GetCellValueAsString("A" + x);
                        if (invoice == "" || invoice == null)
                        {
                            invoice = "0";
                        }
                        string seq = sl.GetCellValueAsString("B" + x);
                        if (seq == "" || seq == null)
                        {
                            seq = "0";
                        }
                        string partnumber = sl.GetCellValueAsString("C" + x);
                        string authorized = sl.GetCellValueAsString("D" + x);
                        string price = sl.GetCellValueAsString("E" + x);
                        string cost = sl.GetCellValueAsString("F" + x);
                        string loc = sl.GetCellValueAsString("G" + x);
                        string car = sl.GetCellValueAsString("H" + x);
                        string retur = sl.GetCellValueAsString("I" + x);
                        objs.Add(new
                        {

                            invoice = invoice,
                            seq = Convert.ToInt32(seq),
                            coustumer = partnumber,
                            qty = Convert.ToDecimal(authorized),
                            unit = Convert.ToDecimal(price),
                            cost = Convert.ToDecimal(cost),
                            loc = loc,
                            car = car,
                            retur = retur






                        });



                    }


                    if (System.IO.File.Exists(@"wwwroot\documents\" + nombreArchivo.Trim() + ""))
                    {
                        System.IO.File.Delete(@"wwwroot\documents\" + nombreArchivo.Trim() + "");
                    }




                }


                return Json(new { success = true, message = "Approved Import", data = objs });


            }

            return Json(new { success = false, message = "Disapproved Import" });

        }
        [HttpGet]
        public IActionResult Datos(int id)
        {





            csexsw_coustumerVM rma = new csexsw_coustumerVM()
            {
                CSEXSW_Rma = new Models.CSEXSW_Rma(),
                ItemLines = _contenedorTrabajo.csexsw_coustumer.GetAll(a => a.RmaId == id),

                Attachments = _contenedorTrabajo.CSEXSW_Attachmentrma.GetAll(a =>
                    a.RmaId == id && a.AttachmentType == CSEXSW_Attachmentrma.RequestAttachmentType),


            };

            rma.CSEXSW_Rma = _contenedorTrabajo.CSEXSW_Rma.Get(id);

            if (rma == null)
            {
                return NotFound();
            }

            return View(rma);
        }
        [HttpGet]
        public async Task<IActionResult> resubmitrechazo(int id)
        {
            using var requestLock = LockEditableRequest(id);
            var rma = _m10Db.CSEXSW_Rma.Where(s => s.Id == id).FirstOrDefault();
            if (rma == null) return NotFound();
            _m10Db.Entry(rma).Reload();
            var approver = RouteStoredSubmission(rma);
            _m10Db.SaveChanges();
            await NotifySubmittedApproval(rma, approver);
            return Json(true);

        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Desaprobar(string comment, int ids)
        {
            try
            {
                using var requestLock = LockPendingApproval(ids);
                String cadena = User.Identity.Name;
                string delimitador = @"\";
                string[] valores = cadena.Split(delimitador);
                string usuario = valores[1];


                string var = _contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim());

                _contenedorTrabajo.CSEXSW_Rma.Updatedesaprobar(ids, comment, var);
                _contenedorTrabajo.Save();

                var rma = _m10Db.CSEXSW_Rma.FirstOrDefault(x => x.Id == ids);

                if (rma != null)
                {
                    var requester = _m10Db.humres.FirstOrDefault(x => x.res_id == rma.res_id);
                    var firstName = requester.fullname?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Requester";

                    var approver = new RmaApprovalRouting(_m10Db)
                        .GetApproverByEmployeeNumber(rma.res_id_approver);


                    await _emailService.SendRejectNotification(
                        "RMA Request Rejected",
                        rma.Rmarequest,
                        $"""
                        Hello {firstName},<br><br>
                        We regret to inform you that RMA request #{rma.Rmarequest} has been rejected by {approver.Name}.<br><br>
                        The approver provided the following comments:<br><br>
                        {comment}<br><br>
                        If you have any questions or require additional clarification, please contact the approver directly.<br><br>
                        Thank you,<br>
                        Amphenol Industrial Operations RMA System
                        """,
                        new EmailAddress(requester.mail)
                    );
                }
            }
            catch (ApprovalStateChangedException)
            {
                TempData["GlobalNoticeMessage"] = ApprovalStateChangedMessage;
            }

            return RedirectToAction(nameof(Control));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<RedirectToActionResult> Aprobar(string commentt, int idsa)
        {
            try
            {
                using var requestLock = LockPendingApproval(idsa);
                String cadena = User.Identity.Name;
                string delimitador = @"\";
                string[] valores = cadena.Split(delimitador);
                string usuario = valores[1];

                string userId = _contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim());
                return await CompleteApproval(commentt, idsa, userId, false);
            }
            catch (ApprovalStateChangedException)
            {
                TempData["GlobalNoticeMessage"] = ApprovalStateChangedMessage;
                return RedirectToAction(nameof(Control));
            }
        }

        private Approver RouteStoredSubmission(CSEXSW_Rma rma)
        {
            var lines = _m10Db.csexsw_coustumer.Where(x => x.RmaId == rma.Id).ToList();
            if (lines.Count == 0)
                throw new InvalidOperationException("At least one line is required before submission.");
            rma.Totalrmavalues = (double)lines.Sum(x => x.Qty * x.Unit);
            rma.RMA500 = lines.Any(x => x.Unit >= 500) ? "Yes" : "No";
            return new RmaApprovalRouting(_m10Db).Assign(rma,
                RmaApprovalRouting.RequiresCsReview(lines), true, RmaApprovalRouting.ApprovalValue(rma, _500Db));
        }

        private async Task NotifySubmittedApproval(CSEXSW_Rma rma, Approver approver)
        {
            if (rma.Status == RmaRequestStatus.AutoApprove.ToDisplayString())
            {
                await ApproveAutomatically(rma.Id);
                return;
            }
            if (rma.Sumbit == RmaSubmitStatus.NotSubmitted.ToDisplayString()) return;
            var firstName = approver.Name?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Approver";
            var isCsReview = rma.Sumbit == RmaSubmitStatus.CsReviewRequired.ToDisplayString();
            var subject = isCsReview
                ? $"Customer Service review required: RMA request #{rma.Rmarequest}"
                : "RMA Request";
            var message = isCsReview
                ? $"""
                Hello {firstName},<br><br>
                RMA request <strong>#{rma.Rmarequest}</strong> has been routed to you for Customer Service review.<br><br>
                This request contains at least one line without a linked invoice. Please review the request and approve or reject it in the Approval Control screen.<br><br>
                Once approved, the request will continue through the normal RMA approval workflow.<br><br>
                Thank you,<br>
                Amphenol Industrial Operations RMA System
                """
                : $"""
                Hello {firstName},<br><br>
                You have been assigned as the approver for RMA request #{rma.Rmarequest}.<br><br>
                Please review the request details and provide your approval decision.<br><br>
                Thank you,<br>
                Amphenol Industrial Operations RMA System
                """;
            await _emailService.SendApprovalRequestNotification(subject, rma.Rmarequest,
                message,
                new EmailAddress(approver.Email));
        }

        private Task<RedirectToActionResult> ApproveAutomatically(int requestId)
        {
            var request = _m10Db.CSEXSW_Rma.FirstOrDefault(x => x.Id == requestId);
            if (request == null || request.res_id_approver != _autoApprover.Id
                || request.Status != RmaRequestStatus.AutoApprove.ToDisplayString())
                throw new InvalidOperationException("The request is not eligible for automatic approval.");

            return CompleteApproval("RMA auto-approved", requestId, _autoApprover.Id.ToString(), true);
        }

        private async Task<RedirectToActionResult> CompleteApproval(string commentt, int idsa, string userId, bool isAutoApproved)
        {

            var rma = _m10Db.CSEXSW_Rma.FirstOrDefault(x => x.Id == idsa);
            if (rma == null)
                throw new InvalidOperationException("The RMA request was not found.");
            var originalApprover = rma.Approver;
            // Updateaprobar returns "Approved" only after M10 and ERP commit.
            // No CAR jobs, reports, or approval notifications run before then.
            string retorno = _contenedorTrabajo.CSEXSW_Rma.Updateaprobar(idsa, commentt, userId);

            if (retorno == "AutoApprove")
            {
                await ApproveAutomatically(idsa);
                return RedirectToAction(nameof(Control));
            }

            if (isAutoApproved && retorno != "Approved")
            {
                throw new InvalidOperationException(
                    $"Automatic approval for RMA request #{rma.Rmarequest} did not complete ERP approval " +
                    $"(approval result: '{retorno}'). The request was not marked as approved.");
            }

            if (retorno != "Approved" && retorno != "Pending")
            {
                return isAutoApproved ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Control));
            }

            if (retorno == "Approved")
            {
                int idCAR = await _m10Db.csexsw_car.MaxAsync(x => (int?)x.Id) ?? 0;

                var objDesdeDblinea = _m10Db.csexsw_coustumer.Where(s => s.RmaId == idsa).ToList();
                var checkcars = _m10Db.csexsw_coustumer.Count(r => r.RmaId == idsa && r.Car == true);
                if (checkcars > 0)
                {
                    var objDesdeDb = _m10Db.CSEXSW_Rma.FirstOrDefault(s => s.Id == idsa);


                    string Client = (from c in _500Db.arcusfil_sql
                                     where c.cus_no.Contains(objDesdeDb.Customer)
                                     select c.cus_name).First();
                    var objDesdeDbt = new csexsw_car();
                    objDesdeDbt.customercode = objDesdeDb.Customer;
                    objDesdeDbt.Status = "In Process";
                    DateTime fecha = DateTime.Now;
                    objDesdeDbt.Issue_date = fecha;
                    objDesdeDbt.Owner = "8";
                    objDesdeDbt.owner_name = "Benjamin Cervantes";
                    objDesdeDbt.Internalduedate = fecha.AddDays(30);
                    objDesdeDbt.Responsabledate = fecha.AddDays(30);
                    objDesdeDbt.customername = Client;
                    objDesdeDbt.Defectcode = "";
                    objDesdeDbt.Partnumber = "";
                    objDesdeDbt.Rmanumber = objDesdeDb.turno;
                    objDesdeDbt.po = objDesdeDb.Customerpo;
                    objDesdeDbt.sumbit = false;
                    objDesdeDbt.Notes = "RMA Requests No" + objDesdeDb.Rmarequest + "Description: " + objDesdeDb.Description + " Customer complait: " + objDesdeDb.Customercomplait + " Approver: " + objDesdeDb.Approver + " RMA type of request: " + objDesdeDb.Rmatypeofrequest + " Where built: " + objDesdeDb.Wherebuilt;
                    BackgroundJob.Enqueue(() => crearcar(objDesdeDbt, idCAR));
                }

                var report = await _reportService.GenerateReturnMaterialsAuthorizationPDF(rma.turno.Trim().ToString());
                var attachment = new EmailAttachment(report.FileName, report.ContentType, report.Data);

                var custormerServiceRepresentative = _m10Db.humres.FirstOrDefault(x => x.res_id == rma.res_id);
                var notificationRouting = new RmaApprovalRouting(_m10Db);
                var approvalValue = RmaApprovalRouting.ApprovalValue(rma, _500Db);
                var (roleApprovers, missingRoles) = notificationRouting
                    .ResolveCompletionNotificationApprovers(rma, approvalValue);
                if (missingRoles.Count > 0)
                    _logger.LogWarning("No active RMA assignments were found for completion notification roles {Roles}. Request={Request}",
                        string.Join(", ", missingRoles), rma.Rmarequest);

                var internalRecipients = new List<EmailAddress>();
                if (!string.IsNullOrWhiteSpace(custormerServiceRepresentative?.mail))
                    internalRecipients.Add(new EmailAddress(custormerServiceRepresentative.mail));
                internalRecipients.AddRange(roleApprovers
                    .Where(x => !string.IsNullOrWhiteSpace(x.Email))
                    .Select(x => new EmailAddress(x.Email)));

                //Notify Amphenol Team
                await _emailService.SendApproveNotification(
                    "RMA No.",
                    rma.turno.Trim(),
                    $"""
                        RMA request #{rma.Rmarequest} has been approved and assigned RMA number <strong>{rma.turno.Trim()}</strong>.<br><br>
                        The RMA is now ready for customer return. Please coordinate with the customer as needed to ensure the material is returned with the assigned RMA number clearly identified.<br><br>
                        Upon receipt of the material, the Quality team will confirm receipt and begin the evaluation process.<br><br>
                        Thank you,<br>
                        Amphenol Industrial Operations RMA System
                     """,
                    internalRecipients,
                    attachment
                );

                var contact = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(rma.Contact.ToLower())?
                 .Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Requester"; ;

                var returnAddress = GetReturnAddress(rma.Wherebuilt);

                //Notify Customer
                await _emailService.SendCustomerNotification(
                    "RMA Request Approved",
                    rma.turno.Trim(),
                    $"""
                         Hello {contact},<br><br>
                         Your RMA request #{rma.Rmarequest} has been approved and assigned RMA number
                         <strong>{rma.turno.Trim()}</strong>.<br><br>
                         Please find the approved RMA document attached to this email. The document
                         contains the information needed to proceed with the return of the material.<br><br>
                         <strong>Please return the material to:</strong><br>
                         {returnAddress}<br><br>
                         If you have any questions or require additional assistance, please contact
                         our customer service team.<br><br>
                         Thank you for choosing Amphenol Industrial Operations.<br><br>
                         Amphenol Industrial Operations RMA System
                     """,
                    new EmailAddress(rma.Email),
                    attachment
                );
            }
            else
            {
                var newApprover = new RmaApprovalRouting(_m10Db)
                    .GetApproverByEmployeeNumber(rma.res_id_approver);
                var approverFirstname = newApprover.Name?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Approver";

                if (rma.Sumbit == RmaSubmitStatus.Submitted.ToDisplayString())
                {
                    await _emailService.SendApprovalRequestNotification(
                        "RMA Request",
                        rma.Rmarequest,
                        $"""
                        Hello {approverFirstname},<br><br>
                        {originalApprover} has approved RMA request #{rma.Rmarequest}. As part of the approval workflow, this request now requires your review and approval.<br><br>
                        Please review the request details and provide your approval decision at your earliest convenience.<br><br>
                        Thank you,<br>
                        Amphenol Industrial Operations RMA System
                     """,
                        new EmailAddress(newApprover.Email)
                    );
                }


            }

            return isAutoApproved ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Control));
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Editapprovers(CSEXSW_Approver rma)
        {
            if (ModelState.IsValid)
            {
                _contenedorTrabajo.CSEXSW_Approver.Update(rma);

                _contenedorTrabajo.Save();


            }

            return RedirectToAction("approvers", "Rma", new { });

        }

        private static int FormatRequestId(int requestSequence)
        {
            if (requestSequence < 0 || requestSequence > 9_999_999)
                throw new InvalidOperationException("The RMA request sequence cannot be represented with the required 8 prefix.");

            return int.Parse($"8{requestSequence:D4}");
        }

        [HttpGet]
        public IActionResult Create()
        {
            var requestId = 1;
            try
            {
                requestId = _contenedorTrabajo.CSEXSW_Rma.Releaserma();
            }
            catch (Exception)
            {

            }

            var rmaViewModel = new RmaViewModel(requestId);

            return View(rmaViewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RmaViewModel vm, string submitAction)
        {
            await ValidateManualRmaLines(vm.Lines);
            if (!vm.Lines.Any())
            {
                ModelState.AddModelError(nameof(vm.Lines), "At least one line is required.");
            }

            if (!ModelState.IsValid)
            {
                var requestId = 80001;
                try
                {
                    requestId = FormatRequestId(_contenedorTrabajo.CSEXSW_Rma.Releaserma());
                }
                catch (Exception)
                {

                }

                vm.RequestId = requestId;
                vm.InitializeLookups();
                foreach (var line in vm.Lines)
                {
                    line.InitializeLookups();
                }
                return View(vm);
            }

            var requester = User.Identity?.Name?.Split('\\').LastOrDefault();

            if (string.IsNullOrWhiteSpace(requester))
            {
                throw new InvalidOperationException("Unable to determine current user.");
            }

            var formattedCustomerId = vm.CustomerId.Trim().PadLeft(20, ' ');

            string customerPartNumber = vm.Lines.FirstOrDefault().PartNumber ?? "";

            string requesterUserId = _contenedorTrabajo.csexsw_dibujo.usuario(requester);

            string requesterFullname = _m10Db.humres.First(x => x.res_id == int.Parse(requesterUserId)).fullname;

            var submitStatus = string.Equals(submitAction, "submit", StringComparison.OrdinalIgnoreCase) ?
                RmaSubmitStatus.Submitted : RmaSubmitStatus.NotSubmitted;

            CSEXSW_Rma rma = new()
            {
                // The request number is assigned from the database identity after
                // insertion. Do not use the preview value from the Create page:
                // two users can receive the same IDENT_CURRENT + 1 preview.
                Rmarequest = null,
                Customer = vm.CustomerId,
                Customerpartno = customerPartNumber,
                Customerpo = vm.PoNumber,
                Description = vm.Description,
                Contact = vm.Contact,
                Email = vm.ContactEmail,
                Phone = vm.PhoneNumber,
                Ext = vm.ExtensionNumber,
                Fax = vm.Fax,
                Company = vm.CompanyEmail,
                Customercomplait = vm.Complaint,
                Wherebuilt = vm.SelectedBuildLocation,
                Ship_To = vm.ShipTo,
                reason = vm.SelectedReason,
                Status = RmaRequestStatus.Pending.ToDisplayString(),
                Sumbit = submitStatus.ToDisplayString(),
                Preparado = requesterFullname,
                res_id = int.Parse(getResId()),
                Date = vm.Date.ToString("MM/dd/yyyy"),
                Rmatypeofrequest = vm.SelectedRequestType,
                Totalrmavalues = (double)vm.TotalValue,
                RMA500 = vm.HasLineOverThreshold ? "Yes" : "No"
            };

            var isSubmitted = !string.Equals(submitAction, "save", StringComparison.OrdinalIgnoreCase);
            var approver = new RmaApprovalRouting(_m10Db).Assign(rma,
                vm.Lines.Any(x => x.NoInvoice), isSubmitted,
                isSubmitted ? RmaApprovalRouting.ApprovalValue(rma, _500Db) : null);

            await using (var transaction = await _m10Db.Database.BeginTransactionAsync())
            {

                try
                {
                    await _m10Db.CSEXSW_Rma.AddAsync(rma);
                    await _m10Db.SaveChangesAsync();

                    // Use this row's actual identity so concurrent requests remain unique,
                    // while preserving the required 8-prefixed request-number format.
                    rma.Rmarequest = FormatRequestId(rma.Id).ToString(CultureInfo.InvariantCulture);
                    await _m10Db.SaveChangesAsync();

                    await SaveLines(rma.Id, vm.Lines);
                    await SaveAttachments(rma, vm.UploadedFiles);

                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            //BackgroundJob.Enqueue(() => SendRmaCreationNotification(idRma, approvalFlow));

            await NotifySubmittedApproval(rma, approver);

            return RedirectToAction(nameof(Index));
        }
        private async Task ValidateManualRmaLines(List<RmaLineViewModel> lines)
        {
            if (lines == null) return;
            var indexes = Request.Form["Lines.Index"].ToArray();
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                if (!line.NoInvoice || string.IsNullOrWhiteSpace(line.PartNumber)) continue;
                var part = line.PartNumber.Trim();
                var item = await _500Db.imitmidx_sql.AsNoTracking()
                    .Where(x => x.item_no.Trim() == part).Select(x => x.item_no).FirstOrDefaultAsync();
                if (item == null)
                {
                    var formIndex = index < indexes.Length ? indexes[index] : index.ToString();
                    ModelState.AddModelError($"Lines[{formIndex}].PartNumber", "Part number not found in ERP. Select an existing part.");
                }
                else line.PartNumber = item.Trim();
            }
        }

        private async Task SaveLines(int rmaId, List<RmaLineViewModel> vmLines)
        {
            if (rmaId is <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rmaId), rmaId, "RMA ID must be greater than zero.");
            }
            if (vmLines is null || !vmLines.Any())
            {
                throw new ArgumentException("At least one RMA line is required.", nameof(vmLines));
            }

            var lines = vmLines.Select((line, index) => new csexsw_coustumer
            {
                Invoice = line.StoredInvoiceNumber,
                Qty = decimal.Round(line.AuthorizedQuantity, 4),
                Seq = line.GetStoredSequenceNumber(),
                Car = line.GenerateCAR,
                Coustumer = line.PartNumber ?? string.Empty,
                Retur = line.ReturnCode ?? string.Empty,
                Loc = line.SelectedLocation ?? string.Empty,
                Action = line.SelectedAction ?? string.Empty,
                Cost = Math.Round(line.UnitCost, 4),
                Unit = Math.Round(line.Price, 4),
                RmaId = rmaId,
                rma_seq_no = index + 1
            });

            await _m10Db.csexsw_coustumer.AddRangeAsync(lines);

            await _m10Db.SaveChangesAsync();
        }
        private async Task SaveAttachments(CSEXSW_Rma rma, List<IFormFile> attachments)
        {
            if (attachments is null || !attachments.Any())
            {
                return;
            }

            string directory = Path.Combine(rootE, "RMA", rma.Rmarequest.Trim(), "Attachments");

            Directory.CreateDirectory(directory);

            foreach (var file in attachments)
            {
                var fileId = Guid.NewGuid();
                var extension = Path.GetExtension(file.FileName);

                var storedFileName = $"{fileId}{extension}";

                string fullPath = Path.Combine(directory, storedFileName);

                await using var stream = new FileStream(fullPath, FileMode.Create);
                await file.CopyToAsync(stream);

                await _m10Db.CSEXSW_Attachmentrma.AddAsync(new CSEXSW_Attachmentrma
                {
                    Documento = storedFileName,
                    DisplayName = Path.GetFileName(file.FileName).Trim(),
                    RmaId = rma.Id,
                    AttachmentType = CSEXSW_Attachmentrma.RequestAttachmentType
                });
            }

            await _m10Db.SaveChangesAsync();
        }
        private Approver GetApproverInformation(humres employee)
        {
            return new Approver
            {
                Id = employee.res_id,
                Email = employee.mail,
                Name = employee.fullname
            };
        }
        [HttpGet]
        public async Task<IActionResult> Edit(int requestId, string? returnUrl)
        {
            var resolvedReturnUrl = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Action(nameof(Index), "Rma");

            var returnPageTitle = resolvedReturnUrl?.Contains("/Control", StringComparison.OrdinalIgnoreCase) == true ? "Request Approvals" : "RMA Requests";

            RmaViewModel rmaViewModel = new()
            {
                ReturnPageTitle = returnPageTitle,
                ReturnUrl = resolvedReturnUrl,
            };

            if (requestId <= 0)
            {
                TempData["ErrorTitle"] = "RMA Not Found";
                TempData["ErrorMessage"] = "The requested RMA could not be found.";
                return View(rmaViewModel);
            }

            var rma = await _m10Db.CSEXSW_Rma
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == requestId);

            if (rma is null)
            {
                TempData["ErrorTitle"] = "RMA Not Found";
                TempData["ErrorMessage"] = "The requested RMA could not be found.";
                return View(rmaViewModel);
            }

            var currentUser = User.Identity?.Name?.Split('\\').LastOrDefault();

            if (string.IsNullOrWhiteSpace(currentUser))
            {
                TempData["ErrorTitle"] = "Unable to Verify User";
                TempData["ErrorMessage"] = "Your user account could not be verified.";
                return View(rmaViewModel);
            }

            var requesterUserIdString = _contenedorTrabajo.csexsw_dibujo.usuario(currentUser);

            if (!int.TryParse(requesterUserIdString, out var requesterUserId))
            {
                TempData["ErrorTitle"] = "User Not Found";
                TempData["ErrorMessage"] = "Your user account is not registered in the system.";
                return View(rmaViewModel);
            }

            var isRequester = rma.res_id == requesterUserId;
            var canEdit = isRequester && rma.CanEdit;

            if (!canEdit)
            {
                TempData["ErrorTitle"] = "Access Denied";
                TempData["ErrorMessage"] = rma.CanEdit
                    ? "Only the requester can edit this RMA."
                    : "This RMA cannot be edited while awaiting approval or after approval. Ask the approver to return it for changes.";
                return View(rmaViewModel);
            }

            var editLines = await _m10Db.csexsw_coustumer
                .AsNoTracking()
                .Where(x => x.CSEXSW_Rma == rma)
                .Select(x => new RmaLineViewModel
                {
                    Id = x.Id,
                    AuthorizedQuantity = (int)x.Qty,
                    GenerateCAR = x.Car,
                    InvoiceNumber = x.Invoice,
                    NoInvoice = x.Invoice == null || x.Invoice.Trim() == "" || x.Invoice.Trim() == "0",
                    PartNumber = x.Coustumer,
                    Price = x.Unit,
                    ReturnCode = x.Retur,
                    RmaRequestId = x.RmaId,
                    SelectedAction = x.Action,
                    SelectedLocation = x.Loc,
                    SequenceNumber = x.Seq,
                    UnitCost = x.Cost
                }).ToListAsync();
            var defaultLineLocation = RmaViewModel.GetDefaultLineLocation(rma.Wherebuilt);
            if (defaultLineLocation != null)
            {
                foreach (var line in editLines)
                {
                    line.SelectedLocation = defaultLineLocation;
                }
            }

            string directory = Path.Combine(rootE, "RMA", rma.Rmarequest.Trim(), "Attachments");

            rmaViewModel = new()
            {
                Attachments = await _m10Db.CSEXSW_Attachmentrma
                     .AsNoTracking()
                     .Where(x => x.RmaId == rma.Id && x.AttachmentType == CSEXSW_Attachmentrma.RequestAttachmentType)
                     .Select(x => new RmaAttachmentViewModel
                     {
                         Id = x.Id,
                         FileName = x.DisplayName ?? x.Documento,
                         FilePath = Path.Combine(directory, x.Documento)
                     }).ToListAsync(),
                Comments = rma.Comment,
                CompanyEmail = rma.Company,
                Complaint = rma.Customercomplait,
                Contact = rma.Contact,
                ContactEmail = rma.Email,
                CustomerId = rma.Customer,
                Date = Convert.ToDateTime(rma.Date),
                Description = rma.Description,
                ExtensionNumber = rma.Ext,
                Fax = rma.Fax,
                Lines = editLines,
                PhoneNumber = rma.Phone,
                PoNumber = rma.Customerpo,
                ReturnPageTitle = returnPageTitle,
                ReturnUrl = resolvedReturnUrl,
                RequestId = int.Parse(rma.Rmarequest),
                RequestStatus = RmaRequestStatusExtensions.FromDisplayString(rma.Status),
                SelectedBuildLocation = rma.Wherebuilt,
                SelectedReason = rma.reason,
                SelectedRequestType = rma.Rmatypeofrequest,
                ShipTo = rma.Ship_To,
                SubmitStatus = RmaSubmitStatusExtensions.FromDisplayString(rma.Sumbit)
            };
            rmaViewModel.InitializeLookups();

            return View(rmaViewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(RmaViewModel vm, string submitAction)
        {
            await ValidateManualRmaLines(vm.Lines);
            if (!vm.Lines.Any())
            {
                ModelState.AddModelError(nameof(vm.Lines), "At least one line is required.");
            }

            if (!ModelState.IsValid)
            {
                vm.InitializeLookups();
                foreach (var line in vm.Lines)
                {
                    line.InitializeLookups();
                }
                return View(vm);
            }

            var formattedCustomerId = vm.CustomerId.Trim().PadLeft(20, ' ');

            string customerPartNumber = vm.Lines.FirstOrDefault().PartNumber ?? "";

            using var requestLock = LockEditableRequest(vm.RequestId);
            var rma = await _m10Db.CSEXSW_Rma.FirstOrDefaultAsync(x => x.Id == vm.RequestId);

            if (rma is null)
            {
                return NotFound();
            }

            await _m10Db.Entry(rma).ReloadAsync();
            RmaApprovalGuard.EnsureEditable(rma);

            string requestStatus = string.Equals(submitAction, "save", StringComparison.OrdinalIgnoreCase) ?
                rma.Status : RmaRequestStatus.Pending.ToDisplayString();

            string submitStatus = string.Equals(submitAction, "save", StringComparison.OrdinalIgnoreCase) ?
                rma.Sumbit : RmaSubmitStatus.Submitted.ToDisplayString();

            // Update RMA fields
            rma.Customer = vm.CustomerId;
            rma.Customerpartno = customerPartNumber;
            rma.Customerpo = vm.PoNumber;
            rma.Description = vm.Description;
            rma.Contact = vm.Contact;
            rma.Email = vm.ContactEmail;
            rma.Phone = vm.PhoneNumber;
            rma.Ext = vm.ExtensionNumber;
            rma.Fax = vm.Fax;
            rma.Company = vm.CompanyEmail;
            rma.Customercomplait = vm.Complaint;
            rma.Wherebuilt = vm.SelectedBuildLocation;
            rma.Ship_To = vm.ShipTo;
            rma.reason = vm.SelectedReason;
            rma.Rmatypeofrequest = vm.SelectedRequestType;
            rma.Date = vm.Date.ToString("MM/dd/yyyy");
            rma.Totalrmavalues = (double)vm.TotalValue;
            rma.RMA500 = vm.HasLineOverThreshold ? "Yes" : "No";
            rma.Status = requestStatus;
            rma.Sumbit = submitStatus;

            var isSubmitted = !string.Equals(submitAction, "save", StringComparison.OrdinalIgnoreCase);
            var approver = new RmaApprovalRouting(_m10Db).Assign(rma,
                vm.Lines.Any(x => x.NoInvoice), isSubmitted,
                isSubmitted ? RmaApprovalRouting.ApprovalValue(rma, _500Db) : null);

            var filesToDelete = new List<string>();
            var newlyCreatedFiles = new List<string>();

            await using (var transaction = await _m10Db.Database.BeginTransactionAsync())
            {

                try
                {
                    //update lines
                    await UpdateLines(rma.Id, vm.Lines);
                    // Update / insert / delete attachments
                    var attachmentResult = await UpdateAttachments(rma, vm.Attachments, vm.UploadedFiles);

                    filesToDelete = attachmentResult.FilesToDelete;
                    newlyCreatedFiles = attachmentResult.NewlyCreatedFiles;

                    await _m10Db.SaveChangesAsync();

                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    // DB rolled back, so remove files that were created
                    foreach (var filePath in newlyCreatedFiles)
                    {
                        if (System.IO.File.Exists(filePath))
                        {
                            System.IO.File.Delete(filePath);
                        }
                    }
                    throw;
                }
            }

            // Only delete old files AFTER successful DB commit
            foreach (var filePath in filesToDelete)
            {
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }

            if (!string.Equals(submitAction, "save", StringComparison.OrdinalIgnoreCase))
                await NotifySubmittedApproval(rma, approver);

            if (!string.IsNullOrWhiteSpace(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            {
                return LocalRedirect(vm.ReturnUrl);
            }

            return RedirectToAction(nameof(Index));
        }
        private async Task UpdateLines(int rmaId, List<RmaLineViewModel> vmLines)
        {
            var existingLines = await _m10Db.csexsw_coustumer
                .Where(x => x.RmaId == rmaId)
                .ToListAsync();

            var submittedIds = vmLines
                .Where(x => x.Id > 0)
                .Select(x => x.Id)
                .ToHashSet();

            // Delete lines that were removed from the form
            var linesToDelete = existingLines
                .Where(x => !submittedIds.Contains(x.Id))
                .ToList();

            if (linesToDelete.Count > 0)
            {
                _m10Db.csexsw_coustumer.RemoveRange(linesToDelete);
            }

            // Update existing lines / insert new lines
            for (int i = 0; i < vmLines.Count; i++)
            {
                var vmLine = vmLines[i];

                if (vmLine.Id > 0)
                {
                    var existingLine = existingLines.FirstOrDefault(x => x.Id == vmLine.Id);

                    if (existingLine is null)
                    {
                        throw new InvalidOperationException($"RMA line {vmLine.Id} does not belong to RMA {rmaId}.");
                    }

                    existingLine.Invoice = vmLine.StoredInvoiceNumber;
                    existingLine.Qty = decimal.Round(vmLine.AuthorizedQuantity, 4);
                    existingLine.Seq = vmLine.GetStoredSequenceNumber();
                    existingLine.Car = vmLine.GenerateCAR;
                    existingLine.Coustumer = vmLine.PartNumber ?? string.Empty;
                    existingLine.Retur = vmLine.ReturnCode ?? string.Empty;
                    existingLine.Loc = vmLine.SelectedLocation ?? string.Empty;
                    existingLine.Action = vmLine.SelectedAction ?? string.Empty;
                    existingLine.Cost = Math.Round(vmLine.UnitCost, 4);
                    existingLine.Unit = Math.Round(vmLine.Price, 4);

                    // Re-number based on current form order
                    existingLine.rma_seq_no = i + 1;
                }
                else
                {
                    var newLine = new csexsw_coustumer
                    {
                        Invoice = vmLine.StoredInvoiceNumber,
                        Qty = decimal.Round(vmLine.AuthorizedQuantity, 4),
                        Seq = vmLine.GetStoredSequenceNumber(),
                        Car = vmLine.GenerateCAR,
                        Coustumer = vmLine.PartNumber ?? string.Empty,
                        Retur = vmLine.ReturnCode ?? string.Empty,
                        Loc = vmLine.SelectedLocation ?? string.Empty,
                        Action = vmLine.SelectedAction ?? string.Empty,
                        Cost = Math.Round(vmLine.UnitCost, 4),
                        Unit = Math.Round(vmLine.Price, 4),
                        RmaId = rmaId,
                        rma_seq_no = i + 1
                    };

                    await _m10Db.csexsw_coustumer.AddAsync(newLine);
                }
            }
        }
        private async Task<AttachmentUpdateResult> UpdateAttachments(CSEXSW_Rma rma, List<RmaAttachmentViewModel> attachments, List<IFormFile> uploadedFiles)
        {
            var result = new AttachmentUpdateResult();

            var filesToDelete = new List<string>();

            var existingAttachments =
                await _m10Db.CSEXSW_Attachmentrma
                    .Where(x => x.RmaId == rma.Id && x.AttachmentType == CSEXSW_Attachmentrma.RequestAttachmentType)
                    .ToListAsync();

            var directory = Path.Combine(rootE, "RMA", rma.Rmarequest.Trim(), "Attachments");

            // Remove existing attachments marked for deletion
            foreach (var attachmentVm in attachments
                .Where(x => x.MarkedForDeletion))
            {
                var attachment = existingAttachments
                    .FirstOrDefault(x => x.Id == attachmentVm.Id);

                if (attachment is null)
                {
                    continue;
                }

                var filePath = Path.Combine(directory, attachment.Documento);

                result.FilesToDelete.Add(filePath);

                _m10Db.CSEXSW_Attachmentrma.Remove(attachment);
            }

            // Add new uploads
            foreach (var file in uploadedFiles.Where(x => x.Length > 0))
            {
                Directory.CreateDirectory(directory);

                var extension = Path.GetExtension(file.FileName);

                var storedFileName = $"{Guid.NewGuid()}{extension}";

                var filePath = Path.Combine(
                    directory,
                    storedFileName);

                await using var stream =
                    new FileStream(filePath, FileMode.CreateNew);

                await file.CopyToAsync(stream);

                result.NewlyCreatedFiles.Add(filePath);

                await _m10Db.CSEXSW_Attachmentrma.AddAsync(
                    new CSEXSW_Attachmentrma
                    {
                        Documento = storedFileName,
                        DisplayName = Path.GetFileName(file.FileName).Trim(),
                        RmaId = rma.Id,
                        AttachmentType = CSEXSW_Attachmentrma.RequestAttachmentType
                    });
            }

            return result;
        }

        //[HttpPost]
        //public IActionResult Create(int id, string Rmarequest, string rmastatus, string rmaapprover, string rmasumbit, string rmadata, string rmawherebuilt, double total, string client,
        //                            string rmatypeofrequest, string description, string customercomplait, string rma500, string customerpo, string shipto, string contact, string phone, string ext,
        //                            string fax, string contactemail, string companyemail, string comment, bool finalizado, bool inicio, decimal[] acttion, string[] invoice, short[] seq,
        //                            string[] coustumer, decimal[] qty, decimal[] unit, string[] code, string[] checkcar, string[] loc, string rmareason, string[] actions)
        //{

        //    string num = string.Empty;
        //    try
        //    {
        //        num = $"8{_contenedorTrabajo.CSEXSW_Rma.Releaserma():D4}";
        //    }
        //    catch (Exception ex)
        //    {
        //        Console.WriteLine(string.Concat(ex, " Error generating RMA number"));
        //    }

        //    var rma = BuildRmaModel(id, num, client, rmatypeofrequest, description, customerpo, shipto, contact, phone, ext, fax, contactemail, companyemail, comment, rmadata,
        //                            rmareason, rmawherebuilt, total);

        //    if (!inicio)
        //    {
        //        int idRma = _contenedorTrabajo.CSEXSW_Rma.Releaserma();

        //        BackgroundJob.Schedule(() =>
        //            _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRma, code, unit, checkcar, loc, inicio, actions), TimeSpan.FromSeconds(10)
        //        );

        //        return Json(new { data = "Lineas creadas" });
        //    }


        //    if (!ModelState.IsValid) return Json(new { data = "Model Invalid" });

        //    double rmaTotal = GetRmaTotal(total, client);

        //ProcessRma(rma, rmaTotal, acttion, invoice, seq, qty, coustumer, code, unit, checkcar, loc, inicio, actions);

        //    return Json(new { data = "Terminado" });
        //}


        [HttpGet]
        public async Task<IActionResult> ViewAttachment(int id)
        {
            var attachment = await _m10Db.CSEXSW_Attachmentrma.FirstAsync(x => x.Id == id);

            if (attachment == null)
                return NotFound();

            //var fileBytes = await System.IO.File.ReadAllBytesAsync(attachment.);

            //return File(
            //    fileBytes,
            //    attachment.ContentType,
            //    attachment.FileName);

            return NotFound();
        }

        private double GetRmaTotal(double total, string client)
        {
            var customer = _500Db.arcusfil_sql
                .FirstOrDefault(x => x.cus_no.Trim() == client.Trim());

            if (customer == null)
                return total;

            if (customer.curr_cd != "CNY")
                return total;

            var rate = _500Db.Rate
                .OrderByDescending(x => x.DateL)
                .FirstOrDefault(x => x.SourceCurrency == "USD");

            if (rate == null)
                return total;

            return total / Convert.ToDouble(rate.RateExchange);
        }

        private csexsw_coustumerVM BuildRmaModel(int id, string rmaNumber, string client, string requestType, string description, string customerPo, string shipTo, string contact,
                                                 string phone, string ext, string fax, string contactEmail, string companyEmail, string comment, string rmaDate, string reason,
                                                 string whereBuilt, double total)
        {
            var customerItem = _500Db.oecusitm_sql.FirstOrDefault(x => x.cus_no.Trim() == client.Trim());

            string customerPart = customerItem?.cus_item_no?.Trim() ?? "";

            string usuario = User.Identity.Name.Split('\\')[1];

            string resId = _contenedorTrabajo.csexsw_dibujo.usuario(usuario);

            string fullname = _m10Db.humres.First(x => x.res_id == int.Parse(resId)).fullname;

            return new csexsw_coustumerVM
            {
                CSEXSW_Rma = new CSEXSW_Rma
                {
                    Id = id,
                    Rmarequest = rmaNumber,
                    Customer = client,
                    Customerpartno = customerPart,
                    Customerpo = customerPo,
                    Description = description,
                    Contact = contact,
                    Email = contactEmail,
                    Phone = phone,
                    Ext = ext,
                    Fax = fax,
                    Company = companyEmail,
                    Customercomplait = comment,
                    Wherebuilt = whereBuilt,
                    Ship_To = shipTo,
                    reason = reason,
                    Status = "Pending",
                    Sumbit = "Submitted",
                    Preparado = fullname,
                    res_id = int.Parse(getResId()),
                    Date = rmaDate,
                    Rmatypeofrequest = requestType,
                    Totalrmavalues = total
                }
            };
        }

        public async Task SendRmaCreationNotification(int rmaId, RmaApprovalFlow approvalFlow)
        {

            var rma = _m10Db.CSEXSW_Rma.FirstOrDefault(x => x.Id == rmaId);

            var lines = _m10Db.csexsw_coustumer.Where(x => x.RmaId == rmaId).OrderBy(x => x.rma_seq_no).ToList();


            var subject = $"RMA request {rma.Rmarequest.Trim()} generated";
            var overviewTemplate = await System.IO.File.ReadAllTextAsync(Path.Combine(_hostingEnvironment.ContentRootPath, "Services", "Email", "Templates", "RmaOverview.html"));
            var lineTemplate = await System.IO.File.ReadAllTextAsync(Path.Combine(_hostingEnvironment.ContentRootPath, "Services", "Email", "Templates", "RmaDetailLine.html"));

            overviewTemplate = overviewTemplate.Replace("{Instructions}", "");
            overviewTemplate = overviewTemplate.Replace("{RmaRequestId}", rma.Rmarequest.Trim());
            overviewTemplate = overviewTemplate.Replace("{RequestDate}", rma.Date);
            overviewTemplate = overviewTemplate.Replace("{CustomerNumber}", rma.Customer);
            overviewTemplate = overviewTemplate.Replace("{CustomerName}", rma.cus_name);
            overviewTemplate = overviewTemplate.Replace("{WhereBuilt}", rma.Wherebuilt);
            overviewTemplate = overviewTemplate.Replace("{RequestType}", rma.Rmatypeofrequest);
            overviewTemplate = overviewTemplate.Replace("{Reason}", rma.reason);
            overviewTemplate = overviewTemplate.Replace("{Comments}", rma.Customercomplait);
            overviewTemplate = overviewTemplate.Replace("{Total}", rma.Totalrmavalues.ToString("C", CultureInfo.GetCultureInfo("en-US")));


            var lineSection = string.Empty;
            foreach (var line in lines)
            {
                var newLine = lineTemplate;
                newLine = newLine.Replace("{PartNumber}", line.Coustumer);
                newLine = newLine.Replace("{Qty}", line.Qty.ToString());
                newLine = newLine.Replace("{Price}", line.Unit.ToString("C", CultureInfo.GetCultureInfo("en-US")));
                newLine = newLine.Replace("{LineTotal}", (line.Qty * line.Unit).ToString("C", CultureInfo.GetCultureInfo("en-US")));

                lineSection += newLine;
            }

            overviewTemplate = overviewTemplate.Replace("{RmaLines}", DateTime.Today.Year.ToString());
            overviewTemplate = overviewTemplate.Replace("{Year}", DateTime.Today.Year.ToString());

            //await _emailService.SendEmail(subject, overviewTemplate, [approvalFlow.Approver.Email], approvalFlow.NotifyEmails);
        }


        //[HttpGet]
        //public IActionResult Edit(int id)
        //{

        //    csexsw_coustumerVM rma = new csexsw_coustumerVM()
        //    {
        //        CSEXSW_Rma = new Models.CSEXSW_Rma(),
        //        ItemLines = _contenedorTrabajo.csexsw_coustumer.GetAll(a => a.RmaId == id),

        //        Attachments = _contenedorTrabajo.CSEXSW_Attachmentrma.GetAll(a => a.RmaId == id),


        //    };

        //    rma.CSEXSW_Rma = _contenedorTrabajo.CSEXSW_Rma.Get(id);

        //    if (rma == null)
        //    {
        //        return NotFound();
        //    }

        //    return View(rma);
        //}
        [HttpGet]
        public IActionResult Control()
        {


            return View();
        }
        [HttpPost]
        public IActionResult Save(int id, string Rmarequest, string rmastatus, string rmaapprover, string rmasumbit, string rmadata, string rmawherebuilt, double total, string client, string rmatypeofrequest, string description, string customercomplait, string rma500, string customerpo, string shipto, string contact, string phone, string ext, string fax, string contactemail, string companyemail, string comment,
                bool finalizado, bool inicio, decimal[] acttion, string[] invoice, short[] seq, string[] coustumer, decimal[] qty, decimal[] unit, string[] code, string[] checkcar, string[] loc, string rmareason, string[] actions)
        {
            using var requestLock = id > 0 && _m10Db.CSEXSW_Rma.AsNoTracking().Any(x => x.Id == id)
                ? LockEditableRequest(id) : null;

            csexsw_coustumerVM rma = new csexsw_coustumerVM()
            {
                CSEXSW_Rma = new Models.CSEXSW_Rma()
            };

            var num = "1";
            try
            {
                int id2 = _contenedorTrabajo.CSEXSW_Rma.Releaserma();

                num = "8" + id2.ToString("D4");

            }
            catch (Exception)
            {

            }
            rma.CSEXSW_Rma.Approver = rmaapprover;
            rma.CSEXSW_Rma.Contact = contact;
            rma.CSEXSW_Rma.Email = contactemail;
            rma.CSEXSW_Rma.Ext = ext;
            rma.CSEXSW_Rma.Company = companyemail;
            rma.CSEXSW_Rma.Fax = fax;
            rma.CSEXSW_Rma.Phone = phone;
            rma.CSEXSW_Rma.reason = rmareason;
            rma.CSEXSW_Rma.Wherebuilt = rmawherebuilt;
            rma.CSEXSW_Rma.Ship_To = shipto;
            rma.CSEXSW_Rma.Customercomplait = comment;
            rma.CSEXSW_Rma.Customerpartno = customerpo;
            rma.CSEXSW_Rma.Customerpo = customerpo;
            rma.CSEXSW_Rma.Date = rmadata;
            rma.CSEXSW_Rma.Description = description;
            rma.CSEXSW_Rma.Preparado = "";
            rma.CSEXSW_Rma.RMA500 = rma500;
            rma.CSEXSW_Rma.Sumbit = rmasumbit;
            rma.CSEXSW_Rma.Rmarequest = num;
            rma.CSEXSW_Rma.Id = id;
            rma.CSEXSW_Rma.Rmatypeofrequest = rmatypeofrequest;
            rma.CSEXSW_Rma.Customer = client;
            rma.CSEXSW_Rma.turno = "";
            rma.CSEXSW_Rma.Status = rmastatus;
            rma.CSEXSW_Rma.Customercomplait = comment;
            rma.CSEXSW_Rma.Totalrmavalues = double.Parse(total.ToString(""));


            int idRMA;

            idRMA = _contenedorTrabajo.CSEXSW_Rma.intRMA();

            String cadena = User.Identity.Name;
            string delimitador = @"\";
            string[] valores = cadena.Split(delimitador);
            string usuario = valores[1];
            string var = _contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim());
            var fullname = _m10Db.humres.Where(s => s.res_id == int.Parse(var)).FirstOrDefault().fullname;
            rma.CSEXSW_Rma.Preparado = fullname;
            rma.CSEXSW_Rma.res_id = int.Parse(getResId());
            rma.CSEXSW_Rma.Status = "Pending";
            rma.CSEXSW_Rma.Sumbit = "Not Submitted";


            if (inicio == true)
            {




                _contenedorTrabajo.CSEXSW_Rma.Add(rma.CSEXSW_Rma);
                _contenedorTrabajo.Save();

                // The legacy form also used IDENT_CURRENT + 1 before insert.
                // Replace that preview with this row's 8-prefixed assigned identity.
                rma.CSEXSW_Rma.Rmarequest = FormatRequestId(rma.CSEXSW_Rma.Id).ToString(CultureInfo.InvariantCulture);
                _contenedorTrabajo.Save();

                idRMA = rma.CSEXSW_Rma.Id;
                BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, actions));

                string rutaPrincipal = _hostingEnvironment.WebRootPath;
                var archivos = HttpContext.Request.Form.Files;
                if (archivos.Count() > 0)
                {
                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
                    {


                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

                    }
                    //Editamos imagen
                    for (int i = 0; i < archivos.Count(); i++)
                    {

                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
                        var extension = Path.GetExtension(archivos[i].FileName);
                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
                        string archivodocumento = nombreArchivo;
                        //subimos nuevamente el archivo
                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
                        {
                            archivos[i].CopyTo(fileStreams);
                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
                            _contenedorTrabajo.Save();
                        }






                    }
                }



                return Json(new { data = "Primeras lineas" });

            }
            // Resolve the selected approver from the role assignment instead of the HR directory.
            if (!string.IsNullOrEmpty(rma.CSEXSW_Rma.Approver))
            {
                var assignment = _m10Db.RmaRoleAssignments.FirstOrDefault(x => x.IsActive
                    && x.EmployeeNumber.HasValue && x.DisplayName == rma.CSEXSW_Rma.Approver);
                if (assignment == null)
                    throw new InvalidOperationException(
                        $"No active RMA role assignment exists for approver '{rma.CSEXSW_Rma.Approver}'.");
                rma.CSEXSW_Rma.Approver = assignment.DisplayName;
                rma.CSEXSW_Rma.res_id_approver = assignment.EmployeeNumber.Value;
                _m10Db.Entry(rma.CSEXSW_Rma).State = EntityState.Modified;
                _m10Db.SaveChanges();
            }
            if (finalizado != true)
            {


                idRMA = rma.CSEXSW_Rma.Id;

                BackgroundJob.Schedule(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, actions),
        TimeSpan.FromSeconds(10));



                return Json(new { data = "Lineas creadas" });

            }


            return Json(new { data = "Terminado" });







        }

        [HttpPost]
        public async Task<IActionResult> Done(int id, string Rmarequest, string rmastatus, string rmaapprover, string rmasumbit, string rmadata, string rmawherebuilt, double total, string client, string rmatypeofrequest, string description, string customercomplait, string rma500, string customerpo, string shipto, string contact, string phone, string ext, string fax, string contactemail, string companyemail, string comment,
            bool finalizado, bool inicio, decimal[] acttion, string[] invoice, short[] seq, string[] coustumer, decimal[] qty, decimal[] unit, string[] code, string[] checkcar, string[] loc, string[] actions)
        {
            using var requestLock = LockEditableRequest(id);
            using var transaction = _m10Db.Database.BeginTransaction();

            csexsw_coustumerVM rma = new csexsw_coustumerVM()
            {
                CSEXSW_Rma = new Models.CSEXSW_Rma(),

            };
            rma.CSEXSW_Rma.Approver = rmaapprover;
            rma.CSEXSW_Rma.Contact = contact;
            rma.CSEXSW_Rma.Email = contactemail;

            rma.CSEXSW_Rma.Ext = ext;
            rma.CSEXSW_Rma.Company = companyemail;
            rma.CSEXSW_Rma.Fax = fax;
            rma.CSEXSW_Rma.Phone = phone;



            rma.CSEXSW_Rma.Wherebuilt = rmawherebuilt;
            rma.CSEXSW_Rma.Ship_To = shipto;
            rma.CSEXSW_Rma.Customercomplait = customercomplait;
            rma.CSEXSW_Rma.Customerpartno = customerpo;
            rma.CSEXSW_Rma.Customerpo = customerpo;
            rma.CSEXSW_Rma.Date = rmadata;
            rma.CSEXSW_Rma.Description = description;
            rma.CSEXSW_Rma.Preparado = "";
            rma.CSEXSW_Rma.RMA500 = rma500;
            rma.CSEXSW_Rma.Sumbit = rmasumbit;
            rma.CSEXSW_Rma.Rmarequest = Rmarequest;
            rma.CSEXSW_Rma.Id = id;
            rma.CSEXSW_Rma.Rmatypeofrequest = rmatypeofrequest;
            rma.CSEXSW_Rma.Customer = client;
            rma.CSEXSW_Rma.turno = "";
            rma.CSEXSW_Rma.Status = rmastatus;
            rma.CSEXSW_Rma.Comment = comment;
            rma.CSEXSW_Rma.Totalrmavalues = double.Parse(total.ToString("#.####"));



            String cadena = User.Identity.Name;
            string delimitador = @"\";
            string[] valores = cadena.Split(delimitador);
            string usuario = valores[1];

            int idRMA = rma.CSEXSW_Rma.Id;
            string var = _contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim());

            rma.CSEXSW_Rma.Preparado = var.Trim();
            rma.CSEXSW_Rma.Status = "Pending";
            rma.CSEXSW_Rma.Sumbit = "Submitted";


            if (inicio == true)
            {
                _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, actions);
                _contenedorTrabajo.Save();
                string rutaPrincipal = _hostingEnvironment.WebRootPath;
                var archivos = HttpContext.Request.Form.Files;
                if (archivos.Count() > 0)
                {
                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
                    {
                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));
                    }
                    //Editamos imagen
                    for (int i = 0; i < archivos.Count(); i++)
                    {
                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
                        var extension = Path.GetExtension(archivos[i].FileName);
                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
                        string archivodocumento = nombreArchivo;
                        //subimos nuevamente el archivo
                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
                        {
                            archivos[i].CopyTo(fileStreams);
                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
                            _contenedorTrabajo.Save();
                        }
                    }
                }
                _contenedorTrabajo.CSEXSW_Rma.Update(rma.CSEXSW_Rma);
                var submittedRequest = _m10Db.CSEXSW_Rma.Single(x => x.Id == id);
                var approver = RouteStoredSubmission(submittedRequest);
                _m10Db.SaveChanges();
                transaction.Commit();
                transaction.Dispose();
                await NotifySubmittedApproval(submittedRequest, approver);
                return Json(new { data = "Primeras lineas" });


            }

            if (finalizado != true)
            {



                _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, actions);



                _contenedorTrabajo.CSEXSW_Rma.Update(rma.CSEXSW_Rma);
                var submittedRequest = _m10Db.CSEXSW_Rma.Single(x => x.Id == id);
                var approver = RouteStoredSubmission(submittedRequest);
                _m10Db.SaveChanges();
                transaction.Commit();
                transaction.Dispose();
                await NotifySubmittedApproval(submittedRequest, approver);
                return Json(new { data = "Lineas creadas" });

            }


            _contenedorTrabajo.CSEXSW_Rma.Update(rma.CSEXSW_Rma);
            var finalRequest = _m10Db.CSEXSW_Rma.Single(x => x.Id == id);
            var finalApprover = RouteStoredSubmission(finalRequest);
            _m10Db.SaveChanges();
            transaction.Commit();
            transaction.Dispose();
            await NotifySubmittedApproval(finalRequest, finalApprover);
            return Json(new { data = "Terminado" });










        }
        public string getResId()
        {
            String cadena = User.Identity.Name;
            string delimitador = @"\";
            string[] valores = cadena.Split(delimitador);
            string id = valores[1];
            var emp = _contenedorTrabajo.csexsw_dibujo.usuario(id);
            return emp;
        }

        [HttpPost]
        public IActionResult Saveedit(int id, string Rmarequest, string rmastatus, string rmaapprover, string rmasumbit, string rmadata, string rmawherebuilt, double total, string client, string rmatypeofrequest, string description, string customercomplait, string rma500, string customerpo, string shipto, string contact, string phone, string ext, string fax, string contactemail, string companyemail, string comment,
            bool finalizado, bool inicio, decimal[] acttion, string[] invoice, short[] seq, string[] coustumer, decimal[] qty, decimal[] unit, string[] code, string[] checkcar, string[] loc)
        {
            using var requestLock = LockEditableRequest(id);
            var currentRequest = _m10Db.CSEXSW_Rma.AsNoTracking().Single(x => x.Id == id);
            var resid = getResId();
            csexsw_coustumerVM rma = new csexsw_coustumerVM()
            {
                CSEXSW_Rma = new Models.CSEXSW_Rma()
            };
            rma.CSEXSW_Rma.Approver = rmaapprover;
            rma.CSEXSW_Rma.Contact = contact;
            rma.CSEXSW_Rma.Email = contactemail;

            rma.CSEXSW_Rma.Ext = ext;
            rma.CSEXSW_Rma.Company = companyemail;
            rma.CSEXSW_Rma.Fax = fax;
            rma.CSEXSW_Rma.Phone = phone;



            rma.CSEXSW_Rma.Wherebuilt = rmawherebuilt;
            rma.CSEXSW_Rma.Ship_To = shipto;
            rma.CSEXSW_Rma.Customercomplait = customercomplait;
            rma.CSEXSW_Rma.Customerpartno = customerpo;
            rma.CSEXSW_Rma.Customerpo = customerpo;
            rma.CSEXSW_Rma.Date = rmadata;
            rma.CSEXSW_Rma.Description = description;
            rma.CSEXSW_Rma.Preparado = "";
            rma.CSEXSW_Rma.RMA500 = rma500;
            rma.CSEXSW_Rma.Sumbit = currentRequest.Sumbit;
            rma.CSEXSW_Rma.Rmarequest = Rmarequest;
            rma.CSEXSW_Rma.Id = id;
            rma.CSEXSW_Rma.Rmatypeofrequest = rmatypeofrequest;
            rma.CSEXSW_Rma.Customer = client;
            rma.CSEXSW_Rma.turno = "";
            rma.CSEXSW_Rma.Status = currentRequest.Status;
            rma.CSEXSW_Rma.Comment = comment;
            rma.CSEXSW_Rma.Totalrmavalues = double.Parse(total.ToString("#.####"));



            String cadena = User.Identity.Name;
            string delimitador = @"\";
            string[] valores = cadena.Split(delimitador);
            string usuario = valores[1];

            int idRMA = rma.CSEXSW_Rma.Id;
            string var = _contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim());
            string fullname = _m10Db.humres.Where(s => s.usr_id == usuario.Trim()).FirstOrDefault().fullname;

            rma.CSEXSW_Rma.Preparado = fullname;
            rma.CSEXSW_Rma.res_id = int.Parse(resid);
            _contenedorTrabajo.CSEXSW_Rma.Update(rma.CSEXSW_Rma);
            //_contenedorTrabajo.Save();
            if (inicio == true)
            {

                _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null);

                //_contenedorTrabajo.Save();

                string rutaPrincipal = _hostingEnvironment.WebRootPath;
                var archivos = HttpContext.Request.Form.Files;
                if (archivos.Count() > 0)
                {
                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
                    {


                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

                    }
                    //Editamos imagen
                    for (int i = 0; i < archivos.Count(); i++)
                    {

                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
                        var extension = Path.GetExtension(archivos[i].FileName);
                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
                        string archivodocumento = nombreArchivo;
                        //subimos nuevamente el archivo
                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
                        {
                            archivos[i].CopyTo(fileStreams);
                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
                            _contenedorTrabajo.Save();
                        }
                    }
                }

                return Json(new { data = "Primeras lineas" });

            }





            if (finalizado != true)
            {



                _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null);



                return Json(new { data = "Lineas creadas" });

            }


            return Json(new { data = "Terminado" });







        }

        [HttpGet]
        public IActionResult DeleteLinea(int id)
        {
            var d = _m10Db.csexsw_coustumer.Where(s => s.Id == id).FirstOrDefault();
            if (d == null) return NotFound();
            using var requestLock = LockEditableRequest(d.RmaId);
            _m10Db.csexsw_coustumer.Remove(d);
            var r = _m10Db.SaveChanges();
            return Json(r > 0 ? true : false);
        }
        [HttpGet]
        public IActionResult AddNewLine(string line)
        {

            var l = JsonConvert.DeserializeObject<csexsw_coustumer>(line);
            if (l == null) return BadRequest();
            using var requestLock = LockEditableRequest(l.RmaId);
            _m10Db.csexsw_coustumer.Add(l);
            var result = _m10Db.SaveChanges();
            return Json(result > 0 ? true : false);
        }

        [HttpGet]
        public IActionResult GetRmaInfo(int id)
        {
            var rma = _m10Db.CSEXSW_Rma.Where(s => s.Id == id).FirstOrDefault();
            var lineas = _m10Db.csexsw_coustumer.OrderByDescending(s => s.Id).Where(r => r.RmaId == rma.Id).ToList();
            var attachments = _m10Db.CSEXSW_Attachmentrma.OrderByDescending(g => g.Id).Where(r => r.RmaId == rma.Id).ToList();

            return Json(new { rma = rma, lines = lineas, files = attachments });
        }



        [HttpGet]
        public async Task<IActionResult> SubmitRMA(int id)
        {
            using var requestLock = LockEditableRequest(id);
            var rma = _m10Db.CSEXSW_Rma.FirstOrDefault(x => x.Id == id);
            if (rma == null) return NotFound();
            _m10Db.Entry(rma).Reload();
            var approver = RouteStoredSubmission(rma);
            _m10Db.SaveChanges();
            await NotifySubmittedApproval(rma, approver);
            return Json(new { data = "Submitted" });
        }

        [HttpGet]
        public IActionResult OpenFileRMA(string rmano, string filename)
        {
            var directoryrma = Path.Combine(rootE, "RMA", rmano, "Attachments", filename);



            var bytes = System.IO.File.ReadAllBytes(directoryrma);
            System.Net.Mime.ContentDisposition cd = new System.Net.Mime.ContentDisposition
            {
                FileName = filename,
                Inline = true  // false = prompt the user for downloading;  true = browser to try to show the file inline
            };
            //string contentType;
            //if (Path.GetExtension(filePath) == ".txt")
            //{
            //    contentType = "text/plain";
            //}
            //else if (Path.GetExtension(filePath) == ".pdf")
            //{
            //    contentType = "application/pdf";
            //}
            //else
            //{
            //    contentType = "application/octet-stream";
            //} 
            Response.Headers.Add("Content-Disposition", cd.ToString());
            return File(bytes, "application/vnd.openxmlformats", filename);

            //using Process fileopener = new Process(); 
            //fileopener.StartInfo.FileName = "explorer";
            //fileopener.StartInfo.Arguments = "\"" + directoryrma + "\"";
            //fileopener.Start(); 
        }
        [HttpGet]
        public IActionResult LoadFilesByRMA(int rmaid)
        {
            var files = _m10Db.CSEXSW_Attachmentrma
                .Where(s => s.RmaId == rmaid && s.AttachmentType == CSEXSW_Attachmentrma.RequestAttachmentType)
                .OrderByDescending(r => r.Id).ToList();
            return Json(files);
        }
        [HttpGet]
        public IActionResult DeleteFileRMA(int id, string rma, string filename)
        {
            var directoryfile = Path.Combine(rootE, "RMA", rma, "Attachments", filename);
            if (_m10Db.CSEXSW_Attachmentrma.Any(s => s.Id == id
                && s.AttachmentType == CSEXSW_Attachmentrma.RequestAttachmentType))
            {
                var file = _m10Db.CSEXSW_Attachmentrma.Where(S => S.Id == id).FirstOrDefault();
                using var requestLock = LockEditableRequest(file.RmaId);
                var parent = _m10Db.CSEXSW_Rma.AsNoTracking().Single(x => x.Id == file.RmaId);
                directoryfile = Path.Combine(rootE, "RMA", parent.Rmarequest.Trim(), "Attachments", file.Documento);
                _m10Db.CSEXSW_Attachmentrma.Remove(file);
                var deleted = _m10Db.SaveChanges();
                if (deleted > 0)
                {
                    if (System.IO.File.Exists(directoryfile))
                    {
                        System.IO.File.Delete(directoryfile);
                    }
                }
            }

            return Json(null);
        }

        [HttpPost]
        public IActionResult SaveFileRMA()
        {
            bool inserted = false;
            //var files = HttpContext.Request.Form.Files;
            var files = Request.Form.Files;
            if (files.Count > 0)
            {
                string rmano = Request.Form["rma"];
                string fname = Request.Form["file"];
                var directoryrma = Path.Combine(rootE, "RMA", rmano, "Attachments");

                int idrma = _m10Db.CSEXSW_Rma.Where(s => s.Rmarequest.Trim() == rmano.Trim()).FirstOrDefault().Id;
                using var requestLock = LockEditableRequest(idrma);

                if (!Directory.Exists(directoryrma))
                {
                    Directory.CreateDirectory(directoryrma);
                }
                for (int i = 0; i < files.Count; i++)
                {
                    string nombrearchivo = Path.GetFileName(files[i].FileName);
                    using (var fs = new FileStream(Path.Combine(directoryrma, nombrearchivo), FileMode.Create))
                    {
                        files[i].CopyTo(fs);
                        _m10Db.CSEXSW_Attachmentrma.Add(new CSEXSW_Attachmentrma()
                        {
                            Documento = nombrearchivo,
                            DisplayName = nombrearchivo,
                            RmaId = idrma,
                            AttachmentType = CSEXSW_Attachmentrma.RequestAttachmentType
                        });
                        _m10Db.SaveChanges();
                    }
                }
                inserted = true;
            }
            return Json(inserted);
        }
        [HttpGet]
        public async Task<IActionResult> DownloadReport(string rma)
        {
            if (string.IsNullOrWhiteSpace(rma))
            {
                return BadRequest("An RMA number is required.");
            }

            ReportDownloadDto report = await _reportService.GenerateReturnMaterialsAuthorizationPDF(rma);

            return File(report.Data, report.ContentType, report.FileName);
        }


        // [HttpPost]

        // public IActionResult Edit(int id, string Rmarequest, string rmastatus, string rmaapprover, string rmasumbit, string rmadata, string rmawherebuilt, double total, string client, string rmatypeofrequest, string description, string customercomplait, string rma500, string customerpo, string shipto, string contact, string phone, string ext, string fax, string contactemail, string companyemail, string comment,
        // bool finalizado, bool inicio, decimal[] acttion, string[] invoice, short[] seq, string[] coustumer, decimal[] qty, decimal[] unit, string[] code, string[] checkcar, string[] loc)
        // {
        //     var arcusfil_sql = new arcusfil_sql();

        //     double tipo_cambio = total;
        //     arcusfil_sql = _context.arcusfil_sql.Where(a => a.cus_no == client).FirstOrDefault();

        //     var moneda = arcusfil_sql.curr_cd;


        //     if (moneda == "CNY")
        //     {

        //         var rate = _context.Rate.Where(a => a.DateL == _context.Rate.Max(a => a.DateL) && a.SourceCurrency == "USD").FirstOrDefault();
        //         tipo_cambio = Convert.ToDouble(total) / Convert.ToDouble(rate.RateExchange);


        //     }


        //     csexsw_coustumerVM rma = new csexsw_coustumerVM()
        //     {
        //         CSEXSW_Rma = new Models.CSEXSW_Rma(),

        //     };
        //     rma.CSEXSW_Rma.Approver = rmaapprover;
        //     rma.CSEXSW_Rma.Contact = contact;
        //     rma.CSEXSW_Rma.Email = contactemail;

        //     rma.CSEXSW_Rma.Ext = ext;
        //     rma.CSEXSW_Rma.Company = companyemail;
        //     rma.CSEXSW_Rma.Fax = fax;
        //     rma.CSEXSW_Rma.Phone = phone;



        //     rma.CSEXSW_Rma.Wherebuilt = rmawherebuilt;
        //     rma.CSEXSW_Rma.Ship_To = shipto;
        //     rma.CSEXSW_Rma.Customercomplait = customercomplait;
        //     rma.CSEXSW_Rma.Customerpartno = customerpo;
        //     rma.CSEXSW_Rma.Customerpo = customerpo;
        //     rma.CSEXSW_Rma.Date = rmadata;
        //     rma.CSEXSW_Rma.Description = description;
        //     rma.CSEXSW_Rma.Preparado = "";
        //     rma.CSEXSW_Rma.RMA500 = rma500;
        //     rma.CSEXSW_Rma.Sumbit = rmasumbit;
        //     rma.CSEXSW_Rma.Rmarequest = Rmarequest;
        //     rma.CSEXSW_Rma.Id = id;
        //     rma.CSEXSW_Rma.Rmatypeofrequest = rmatypeofrequest;
        //     rma.CSEXSW_Rma.Customer = client;
        //     rma.CSEXSW_Rma.turno = "";
        //     rma.CSEXSW_Rma.Status = rmastatus;
        //     rma.CSEXSW_Rma.Comment = comment;
        //     rma.CSEXSW_Rma.Totalrmavalues = double.Parse(total.ToString("#.####"));

        //     String cadena = User.Identity.Name;
        //     string delimitador = @"\";
        //     string[] valores = cadena.Split(delimitador);
        //     string usuario = valores[1];


        //     string var = _contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim());
        //     rma.CSEXSW_Rma.Preparado = var.Trim();
        //     rma.CSEXSW_Rma.Status = "Pending";
        //     rma.CSEXSW_Rma.Sumbit = "Submitted";
        //     string rutaPrincipal = _hostingEnvironment.WebRootPath;
        //     var archivos = HttpContext.Request.Form.Files;
        //     int idRMA = id;


        //     if (inicio == true)
        //     {

        //         if (ModelState.IsValid)
        //         {


        //             string QM = _context2.CSEXSW_Approver.Where(a => a.Rango == "QM").Select(a => a.Approver).FirstOrDefault();
        //             string QD = _context2.CSEXSW_Approver.Where(a => a.Rango == "QD").Select(a => a.Approver).FirstOrDefault();
        //             string GM = _context2.CSEXSW_Approver.Where(a => a.Rango == "GM").Select(a => a.Approver).FirstOrDefault();
        //             string Dee = _context2.CSEXSW_Approver.Where(a => a.Rango == "Dee").Select(a => a.Approver).FirstOrDefault();
        //             string Controller = _context2.CSEXSW_Approver.Where(a => a.Rango == "Controller").Select(a => a.Approver).FirstOrDefault();
        //             string CSM = _context2.CSEXSW_Approver.Where(a => a.Rango == "CSM").Select(a => a.Approver).FirstOrDefault();
        //             string mail1 = _context2.humres.Where(a => a.fullname == QM).Select(a => a.mail).FirstOrDefault();
        //             string mail2 = _context2.humres.Where(a => a.fullname == QD).Select(a => a.mail).FirstOrDefault();
        //             string mail3 = _context2.humres.Where(a => a.fullname == GM).Select(a => a.mail).FirstOrDefault();
        //             string mail4 = _context2.humres.Where(a => a.fullname == Dee).Select(a => a.mail).FirstOrDefault();
        //             string mail5 = _context2.humres.Where(a => a.fullname == Controller).Select(a => a.mail).FirstOrDefault();
        //             string mail6 = _context2.humres.Where(a => a.fullname == CSM).Select(a => a.mail).FirstOrDefault();
        //             string mailp = _context2.humres.Where(a => a.fullname == var).Select(a => a.mail).FirstOrDefault();



        //             if (rma.CSEXSW_Rma.Wherebuilt == "Nogales" || rma.CSEXSW_Rma.Wherebuilt == "Endicott")
        //             {
        //                 if (rma.CSEXSW_Rma.Rmatypeofrequest == "VALUE ADD RMA" || rma.CSEXSW_Rma.Rmatypeofrequest == "CREDIT & REPLACE" || rma.CSEXSW_Rma.Rmatypeofrequest == "CREDIT ONLY")
        //                 {
        //                     if (tipo_cambio <= 4999)
        //                     {
        //                         rma.CSEXSW_Rma.Approver = QM;

        //                         BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));



        //                         _contenedorTrabajo.Save();
        //                         if (archivos.Count() > 0)
        //                         {
        //                             if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                             {


        //                                 Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                             }
        //                             //Editamos imagen
        //                             for (int i = 0; i < archivos.Count(); i++)
        //                             {

        //                                 string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                                 var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                                 var extension = Path.GetExtension(archivos[i].FileName);
        //                                 var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                                 string archivodocumento = nombreArchivo;
        //                                 //subimos nuevamente el archivo
        //                                 using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                                 {
        //                                     archivos[i].CopyTo(fileStreams);
        //                                     _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                     _contenedorTrabajo.Save();
        //                                 }






        //                             }
        //                         }




        //                         BackgroundJob.Schedule(() => ScheduleJob(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));




        //                     }

        //                     if (tipo_cambio >= 5000 && tipo_cambio <= 19999.99)
        //                     {

        //                         rma.CSEXSW_Rma.Approver = QD;

        //                         BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));





        //                         _contenedorTrabajo.Save();
        //                         if (archivos.Count() > 0)
        //                         {
        //                             if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                             {


        //                                 Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                             }
        //                             //Editamos imagen
        //                             for (int i = 0; i < archivos.Count(); i++)
        //                             {

        //                                 string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                                 var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                                 var extension = Path.GetExtension(archivos[i].FileName);
        //                                 var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                                 string archivodocumento = nombreArchivo;
        //                                 //subimos nuevamente el archivo
        //                                 using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                                 {
        //                                     archivos[i].CopyTo(fileStreams);
        //                                     _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                     _contenedorTrabajo.Save();
        //                                 }






        //                             }
        //                         }



        //                         BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     }

        //                     if (tipo_cambio >= 20000)
        //                     {
        //                         rma.CSEXSW_Rma.Approver = QD;

        //                         BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));




        //                         _contenedorTrabajo.Save();
        //                         if (archivos.Count() > 0)
        //                         {
        //                             if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                             {


        //                                 Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                             }
        //                             //Editamos imagen
        //                             for (int i = 0; i < archivos.Count(); i++)
        //                             {

        //                                 string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                                 var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                                 var extension = Path.GetExtension(archivos[i].FileName);
        //                                 var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                                 string archivodocumento = nombreArchivo;
        //                                 //subimos nuevamente el archivo
        //                                 using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                                 {
        //                                     archivos[i].CopyTo(fileStreams);
        //                                     _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                     _contenedorTrabajo.Save();
        //                                 }






        //                             }
        //                         }



        //                         BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     }
        //                 }

        //                 if (rma.CSEXSW_Rma.Rmatypeofrequest == "DISTY SCRAP ALLOWANCE")

        //                 {
        //                     //if (rma.CSEXSW_Rma.RMA500 == "Yes")
        //                     //{
        //                     rma.CSEXSW_Rma.Approver = QD;

        //                     BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                     _contenedorTrabajo.Save();
        //                     if (archivos.Count() > 0)
        //                     {
        //                         if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                         {


        //                             Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                         }
        //                         //Editamos imagen
        //                         for (int i = 0; i < archivos.Count(); i++)
        //                         {

        //                             string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                             var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                             var extension = Path.GetExtension(archivos[i].FileName);
        //                             var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                             string archivodocumento = nombreArchivo;
        //                             //subimos nuevamente el archivo
        //                             using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                             {
        //                                 archivos[i].CopyTo(fileStreams);
        //                                 _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                 _contenedorTrabajo.Save();
        //                             }






        //                         }
        //                     }



        //                     BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     //                        }
        //                     //                        else
        //                     //                        {
        //                     //                            if (tipo_cambio <= 4999)
        //                     //                            {
        //                     //                                var nextrma = (from c in _context.OERMACTL_SQL
        //                     //                                               where c.ID == 1
        //                     //                                               select c.ctl_next_order_no).First();


        //                     //                                int x = Int32.Parse(nextrma);

        //                     //                                string numString = x.ToString();
        //                     //                                x = x + 1;
        //                     //                                var numeroFormato = x.ToString("D8");
        //                     //                                _context.SaveChanges();


        //                     //                                var objDesdeDbz = _context.OERMACTL_SQL.FirstOrDefault(s => s.ID == 1);
        //                     //                                objDesdeDbz.ctl_next_order_no = numeroFormato;
        //                     //                                rma.CSEXSW_Rma.Approver = "";
        //                     //                                rma.CSEXSW_Rma.turno = numString;
        //                     //                                rma.CSEXSW_Rma.Status = "Approved";




        //                     //                                string cus = "";
        //                     //                                char pad = ' ';
        //                     //                                if (rma.CSEXSW_Rma.Customer != null)
        //                     //                                {
        //                     //                                    cus = rma.CSEXSW_Rma.Customer.PadRight(20, pad);
        //                     //                                }


        //                     //                                string retorno = _contenedorTrabajo.OERDTFIL_SQL.lineas(rma.CSEXSW_Rma, idRMA, numString, cus, acttion, invoice, seq, qty, coustumer, code, unit, checkcar, loc);


        //                     //                                _contenedorTrabajo.Save();

        //                     //                                if (retorno == "Approved")
        //                     //                                {
        //                     //                                    int idCAR = 0;

        //                     //                                    ArrayList objs = new ArrayList();
        //                     //                                    string connectionString = ConnectionM10.Connection;
        //                     //                                    var values = new List<Dictionary<string, object>>();
        //                     //                                    using (SqlConnection cn = new SqlConnection(connectionString))
        //                     //                                    {
        //                     //                                        cn.Open();
        //                     //                                        string query = @"SELECT IDENT_CURRENT('csexsw_car') as IdActual,
        //                     //IDENT_SEED('csexsw_car') as IdInicial,
        //                     //IDENT_INCR('csexsw_car') as Incremento";
        //                     //                                        SqlCommand cmd = new SqlCommand(query, cn);

        //                     //                                        SqlDataReader rdr = cmd.ExecuteReader();


        //                     //                                        //get the data reader, etc.
        //                     //                                        while (rdr.Read())
        //                     //                                        {
        //                     //                                            objs.Add(new
        //                     //                                            {
        //                     //                                                IdActual = rdr["IdActual"],
        //                     //                                                IdInicial = rdr["IdInicial"],
        //                     //                                                Incremento = rdr["Incremento"]


        //                     //                                            });


        //                     //                                            idCAR = Convert.ToInt32(rdr["IdActual"]);
        //                     //                                        }



        //                     //                                        cn.Close();
        //                     //                                    }

        //                     //                                    var objDesdeDblinea = _context2.csexsw_coustumer.Where(s => s.RmaId == idRMA).ToList();
        //                     //                                    var checkcars = _context2.csexsw_coustumer.Count(r => r.RmaId == idRMA && r.Car == true);
        //                     //                                    if (checkcars > 0)
        //                     //                                    {






        //                     //                                        idCAR = idCAR + 1;
        //                     //                                        var objDesdeDb = _context2.CSEXSW_Rma.FirstOrDefault(s => s.Id == idRMA);

        //                     //                                        string numString2 = idCAR.ToString();
        //                     //                                        objDesdeDb.Car = objDesdeDb.Car + "  " + numString2;
        //                     //                                        _context.SaveChanges();
        //                     //                                        string Client = (from c in _context.arcusfil_sql
        //                     //                                                         where c.cus_no.Contains(objDesdeDb.Customer)
        //                     //                                                         select c.cus_name).First();
        //                     //                                        var objDesdeDbt = new csexsw_car();
        //                     //                                        objDesdeDbt.customercode = objDesdeDb.Customer;
        //                     //                                        objDesdeDbt.Status = "In Process";
        //                     //                                        DateTime fecha = DateTime.Now;
        //                     //                                        objDesdeDbt.Issue_date = fecha;
        //                     //                                        objDesdeDbt.Owner = "8";
        //                     //                                        objDesdeDbt.owner_name = "Benjamin Cervantes";
        //                     //                                        objDesdeDbt.Internalduedate = fecha.AddDays(30);
        //                     //                                        objDesdeDbt.Responsabledate = fecha.AddDays(30);
        //                     //                                        objDesdeDbt.customername = Client;
        //                     //                                        objDesdeDbt.Defectcode = "";
        //                     //                                        objDesdeDbt.Partnumber = "";
        //                     //                                        objDesdeDbt.Rmanumber = objDesdeDb.turno;
        //                     //                                        objDesdeDbt.po = objDesdeDb.Customerpo;

        //                     //                                        objDesdeDbt.Notes = "RMA Requests No" + objDesdeDb.Rmarequest + "Description: " + objDesdeDb.Description + " Customer complait: " + objDesdeDb.Customercomplait + " Approver: " + objDesdeDb.Approver + " RMA type of request: " + objDesdeDb.Rmatypeofrequest + " Where built: " + objDesdeDb.Wherebuilt;
        //                     //                                        BackgroundJob.Enqueue(() => crearcar(objDesdeDbt, idCAR));



        //                     //                                    }
        //                     //                                }

        //                     //                                if (archivos.Count() > 0)
        //                     //                                {
        //                     //                                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                     //                                    {


        //                     //                                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                     //                                    }
        //                     //                                    //Editamos imagen
        //                     //                                    for (int i = 0; i < archivos.Count(); i++)
        //                     //                                    {

        //                     //                                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                     //                                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                     //                                        var extension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        string archivodocumento = nombreArchivo;
        //                     //                                        //subimos nuevamente el archivo
        //                     //                                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                     //                                        {
        //                     //                                            archivos[i].CopyTo(fileStreams);
        //                     //                                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                     //                                            _contenedorTrabajo.Save();
        //                     //                                        }






        //                     //                                    }
        //                     //                                }



        //                     //                                BackgroundJob.Schedule(() => ScheduleJob3(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     //                            }




        //                     //                            if (tipo_cambio >= 20000)
        //                     //                            {
        //                     //                                rma.CSEXSW_Rma.Approver = QD;

        //                     //                                BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                     //                                _contenedorTrabajo.Save();
        //                     //                                if (archivos.Count() > 0)
        //                     //                                {
        //                     //                                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                     //                                    {


        //                     //                                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                     //                                    }
        //                     //                                    //Editamos imagen
        //                     //                                    for (int i = 0; i < archivos.Count(); i++)
        //                     //                                    {

        //                     //                                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                     //                                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                     //                                        var extension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        string archivodocumento = nombreArchivo;
        //                     //                                        //subimos nuevamente el archivo
        //                     //                                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                     //                                        {
        //                     //                                            archivos[i].CopyTo(fileStreams);
        //                     //                                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                     //                                            _contenedorTrabajo.Save();
        //                     //                                        }






        //                     //                                    }
        //                     //                                }



        //                     //                                BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     //                            }

        //                     //                            if (tipo_cambio >= 5000 && tipo_cambio <= 19999.99)
        //                     //                            {
        //                     //                                rma.CSEXSW_Rma.Approver = QD;

        //                     //                                BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                     //                                _contenedorTrabajo.Save();
        //                     //                                if (archivos.Count() > 0)
        //                     //                                {
        //                     //                                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                     //                                    {


        //                     //                                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                     //                                    }
        //                     //                                    //Editamos imagen
        //                     //                                    for (int i = 0; i < archivos.Count(); i++)
        //                     //                                    {

        //                     //                                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                     //                                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                     //                                        var extension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        string archivodocumento = nombreArchivo;
        //                     //                                        //subimos nuevamente el archivo
        //                     //                                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                     //                                        {
        //                     //                                            archivos[i].CopyTo(fileStreams);
        //                     //                                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                     //                                            _contenedorTrabajo.Save();
        //                     //                                        }






        //                     //                                    }
        //                     //                                }



        //                     //                                BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     //                            }


        //                     //                        }
        //                 }

        //             }

        //             if (rma.CSEXSW_Rma.Wherebuilt == "ATZ" || rma.CSEXSW_Rma.Wherebuilt == "MAO")
        //             {
        //                 if (rma.CSEXSW_Rma.Rmatypeofrequest == "VALUE ADD RMA" || rma.CSEXSW_Rma.Rmatypeofrequest == "CREDIT & REPLACE" || rma.CSEXSW_Rma.Rmatypeofrequest == "CREDIT ONLY")
        //                 {
        //                     if (tipo_cambio <= 4999)
        //                     {
        //                         rma.CSEXSW_Rma.Approver = QM;
        //                         BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                         _contenedorTrabajo.Save();
        //                         if (archivos.Count() > 0)
        //                         {
        //                             if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                             {


        //                                 Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                             }
        //                             //Editamos imagen
        //                             for (int i = 0; i < archivos.Count(); i++)
        //                             {

        //                                 string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                                 var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                                 var extension = Path.GetExtension(archivos[i].FileName);
        //                                 var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                                 string archivodocumento = nombreArchivo;
        //                                 //subimos nuevamente el archivo
        //                                 using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                                 {
        //                                     archivos[i].CopyTo(fileStreams);
        //                                     _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                     _contenedorTrabajo.Save();
        //                                 }






        //                             }
        //                         }



        //                         BackgroundJob.Schedule(() => ScheduleJob(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     }

        //                     if (tipo_cambio >= 5000 && tipo_cambio <= 19999.99)
        //                     {
        //                         rma.CSEXSW_Rma.Approver = QD;
        //                         BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                         _contenedorTrabajo.Save();
        //                         if (archivos.Count() > 0)
        //                         {
        //                             if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                             {


        //                                 Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                             }
        //                             //Editamos imagen
        //                             for (int i = 0; i < archivos.Count(); i++)
        //                             {

        //                                 string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                                 var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                                 var extension = Path.GetExtension(archivos[i].FileName);
        //                                 var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                                 string archivodocumento = nombreArchivo;
        //                                 //subimos nuevamente el archivo
        //                                 using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                                 {
        //                                     archivos[i].CopyTo(fileStreams);
        //                                     _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                     _contenedorTrabajo.Save();
        //                                 }






        //                             }
        //                         }



        //                         BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));






        //                     }

        //                     if (tipo_cambio >= 20000)
        //                     {

        //                         rma.CSEXSW_Rma.Approver = QD;
        //                         BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                         _contenedorTrabajo.Save();
        //                         if (archivos.Count() > 0)
        //                         {
        //                             if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                             {


        //                                 Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                             }
        //                             //Editamos imagen
        //                             for (int i = 0; i < archivos.Count(); i++)
        //                             {

        //                                 string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                                 var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                                 var extension = Path.GetExtension(archivos[i].FileName);
        //                                 var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                                 string archivodocumento = nombreArchivo;
        //                                 //subimos nuevamente el archivo
        //                                 using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                                 {
        //                                     archivos[i].CopyTo(fileStreams);
        //                                     _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                     _contenedorTrabajo.Save();
        //                                 }






        //                             }
        //                         }



        //                         BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));



        //                     }
        //                 }

        //                 if (rma.CSEXSW_Rma.Rmatypeofrequest == "DISTY SCRAP ALLOWANCE")

        //                 {
        //                     //if (rma.CSEXSW_Rma.RMA500 == "Yes")

        //                     //{
        //                     rma.CSEXSW_Rma.Approver = QD;
        //                     BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                     _contenedorTrabajo.Save();
        //                     if (archivos.Count() > 0)
        //                     {
        //                         if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                         {


        //                             Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                         }
        //                         //Editamos imagen
        //                         for (int i = 0; i < archivos.Count(); i++)
        //                         {

        //                             string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                             var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                             var extension = Path.GetExtension(archivos[i].FileName);
        //                             var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                             string archivodocumento = nombreArchivo;
        //                             //subimos nuevamente el archivo
        //                             using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                             {
        //                                 archivos[i].CopyTo(fileStreams);
        //                                 _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                                 _contenedorTrabajo.Save();
        //                             }






        //                         }
        //                     }



        //                     BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     //                        }
        //                     //                        else
        //                     //                        {
        //                     //                            if (tipo_cambio <= 4999)
        //                     //                            {
        //                     //                                var nextrma = (from c in _context.OERMACTL_SQL
        //                     //                                               where c.ID == 1
        //                     //                                               select c.ctl_next_order_no).First();


        //                     //                                int x = Int32.Parse(nextrma);

        //                     //                                string numString = x.ToString();
        //                     //                                x = x + 1;
        //                     //                                var numeroFormato = x.ToString("D8");
        //                     //                                _context.SaveChanges();


        //                     //                                var objDesdeDbz = _context.OERMACTL_SQL.FirstOrDefault(s => s.ID == 1);

        //                     //                                objDesdeDbz.ctl_next_order_no = numeroFormato;
        //                     //                                rma.CSEXSW_Rma.Approver = "";
        //                     //                                rma.CSEXSW_Rma.turno = numString;
        //                     //                                rma.CSEXSW_Rma.Status = "Approved";

        //                     //                                idRMA = rma.CSEXSW_Rma.Id;


        //                     //                                string cus = " ";
        //                     //                                char pad = ' ';
        //                     //                                if (rma.CSEXSW_Rma.Customer != null)
        //                     //                                {
        //                     //                                    cus = rma.CSEXSW_Rma.Customer.PadRight(20, pad);
        //                     //                                }





        //                     //                                string retorno = _contenedorTrabajo.OERDTFIL_SQL.lineas(rma.CSEXSW_Rma, idRMA, numString, cus, acttion, invoice, seq, qty, coustumer, code, unit, checkcar, loc);

        //                     //                                if (retorno == "Approved")
        //                     //                                {
        //                     //                                    int idCAR = 0;

        //                     //                                    ArrayList objs = new ArrayList();
        //                     //                                    string connectionString = _configuration.GetConnectionString("ConnectionM10").ToString();
        //                     //                                    var values = new List<Dictionary<string, object>>();
        //                     //                                    using (SqlConnection cn = new SqlConnection(connectionString))
        //                     //                                    {
        //                     //                                        cn.Open();
        //                     //                                        string query = @"SELECT IDENT_CURRENT('csexsw_car') as IdActual,
        //                     //IDENT_SEED('csexsw_car') as IdInicial,
        //                     //IDENT_INCR('csexsw_car') as Incremento";
        //                     //                                        SqlCommand cmd = new SqlCommand(query, cn);

        //                     //                                        SqlDataReader rdr = cmd.ExecuteReader();


        //                     //                                        //get the data reader, etc.
        //                     //                                        while (rdr.Read())
        //                     //                                        {
        //                     //                                            objs.Add(new
        //                     //                                            {
        //                     //                                                IdActual = rdr["IdActual"],
        //                     //                                                IdInicial = rdr["IdInicial"],
        //                     //                                                Incremento = rdr["Incremento"]


        //                     //                                            });


        //                     //                                            idCAR = Convert.ToInt32(rdr["IdActual"]);
        //                     //                                        }



        //                     //                                        cn.Close();
        //                     //                                    }

        //                     //                                    var objDesdeDblinea = _context2.csexsw_coustumer.Where(s => s.RmaId == idRMA).ToList();
        //                     //                                    var checkcars = _context2.csexsw_coustumer.Count(r => r.RmaId == idRMA && r.Car == true);
        //                     //                                    if (checkcars > 0)
        //                     //                                    {




        //                     //                                        idCAR = idCAR + 1;
        //                     //                                        var objDesdeDb = _context2.CSEXSW_Rma.FirstOrDefault(s => s.Id == idRMA);

        //                     //                                        string numString2 = idCAR.ToString();
        //                     //                                        objDesdeDb.Car = objDesdeDb.Car + "  " + numString2;
        //                     //                                        _context.SaveChanges();
        //                     //                                        string Client = (from c in _context.arcusfil_sql
        //                     //                                                         where c.cus_no.Contains(objDesdeDb.Customer)
        //                     //                                                         select c.cus_name).First();
        //                     //                                        var objDesdeDbt = new csexsw_car();
        //                     //                                        objDesdeDbt.customercode = objDesdeDb.Customer;
        //                     //                                        objDesdeDbt.Status = "In Process";
        //                     //                                        DateTime fecha = DateTime.Now;
        //                     //                                        objDesdeDbt.Issue_date = fecha;
        //                     //                                        objDesdeDbt.Owner = "8";
        //                     //                                        objDesdeDbt.owner_name = "Benjamin Cervantes";
        //                     //                                        objDesdeDbt.Internalduedate = fecha.AddDays(30);
        //                     //                                        objDesdeDbt.Responsabledate = fecha.AddDays(30);
        //                     //                                        objDesdeDbt.Partnumber = " ";
        //                     //                                        objDesdeDbt.customername = Client;
        //                     //                                        objDesdeDbt.Defectcode = "";
        //                     //                                        objDesdeDbt.Partnumber = "";
        //                     //                                        objDesdeDbt.Rmanumber = objDesdeDb.turno;
        //                     //                                        objDesdeDbt.po = objDesdeDb.Customerpo;

        //                     //                                        objDesdeDbt.Notes = "RMA Requests No" + objDesdeDb.Rmarequest + "Description: " + objDesdeDb.Description + " Customer complait: " + objDesdeDb.Customercomplait + " Approver: " + objDesdeDb.Approver + " RMA type of request: " + objDesdeDb.Rmatypeofrequest + " Where built: " + objDesdeDb.Wherebuilt;
        //                     //                                        BackgroundJob.Enqueue(() => crearcar(objDesdeDbt, idCAR));


        //                     //                                    }
        //                     //                                }


        //                     //                                _contenedorTrabajo.Save();
        //                     //                                if (archivos.Count() > 0)
        //                     //                                {
        //                     //                                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                     //                                    {


        //                     //                                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                     //                                    }
        //                     //                                    //Editamos imagen
        //                     //                                    for (int i = 0; i < archivos.Count(); i++)
        //                     //                                    {

        //                     //                                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                     //                                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                     //                                        var extension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        string archivodocumento = nombreArchivo;
        //                     //                                        //subimos nuevamente el archivo
        //                     //                                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                     //                                        {
        //                     //                                            archivos[i].CopyTo(fileStreams);
        //                     //                                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                     //                                            _contenedorTrabajo.Save();
        //                     //                                        }






        //                     //                                    }
        //                     //                                }



        //                     //                                BackgroundJob.Schedule(() => ScheduleJob3(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     //                            }




        //                     //                            if (tipo_cambio >= 20000)
        //                     //                            {
        //                     //                                rma.CSEXSW_Rma.Approver = QD;

        //                     //                                BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));


        //                     //                                _contenedorTrabajo.Save();
        //                     //                                if (archivos.Count() > 0)
        //                     //                                {
        //                     //                                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                     //                                    {


        //                     //                                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                     //                                    }
        //                     //                                    //Editamos imagen
        //                     //                                    for (int i = 0; i < archivos.Count(); i++)
        //                     //                                    {

        //                     //                                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                     //                                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                     //                                        var extension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        string archivodocumento = nombreArchivo;
        //                     //                                        //subimos nuevamente el archivo
        //                     //                                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                     //                                        {
        //                     //                                            archivos[i].CopyTo(fileStreams);
        //                     //                                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                     //                                            _contenedorTrabajo.Save();
        //                     //                                        }






        //                     //                                    }
        //                     //                                }



        //                     //                                BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));



        //                     //                            }


        //                     //                            if ((tipo_cambio >= 5000 && tipo_cambio <= 19999.99))

        //                     //                            {
        //                     //                                rma.CSEXSW_Rma.Approver = QD;


        //                     //                                BackgroundJob.Enqueue(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null));

        //                     //                                _contenedorTrabajo.Save();
        //                     //                                if (archivos.Count() > 0)
        //                     //                                {
        //                     //                                    if (!Directory.Exists(Path.Combine(rutaPrincipal, @"documents\documents\rma\")))
        //                     //                                    {


        //                     //                                        Directory.CreateDirectory(Path.Combine(rutaPrincipal, @"documents\documents\rma\"));

        //                     //                                    }
        //                     //                                    //Editamos imagen
        //                     //                                    for (int i = 0; i < archivos.Count(); i++)
        //                     //                                    {

        //                     //                                        string nombreArchivo = Path.GetFileName(archivos[i].FileName);
        //                     //                                        var subidas = Path.Combine(rutaPrincipal, @"documents\documents\rma\");
        //                     //                                        var extension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        var nuevaExtension = Path.GetExtension(archivos[i].FileName);
        //                     //                                        string archivodocumento = nombreArchivo;
        //                     //                                        //subimos nuevamente el archivo
        //                     //                                        using (var fileStreams = new FileStream(Path.Combine(subidas, nombreArchivo), FileMode.Create))
        //                     //                                        {
        //                     //                                            archivos[i].CopyTo(fileStreams);
        //                     //                                            _contenedorTrabajo.csexsw_coustumer.archivos(archivodocumento, idRMA);
        //                     //                                            _contenedorTrabajo.Save();
        //                     //                                        }






        //                     //                                    }
        //                     //                                }



        //                     //                                BackgroundJob.Schedule(() => ScheduleJob2(mail1, mail2, mail3, mail4, mail5, mail6, mailp, rma.CSEXSW_Rma.Rmarequest), TimeSpan.FromMinutes(5));


        //                     //                            }


        //                 }








        //             }







        //         }

        //         _contenedorTrabajo.CSEXSW_Rma.Update(rma.CSEXSW_Rma);
        //         _contenedorTrabajo.Save();

        //         return Json(new { data = "Primeras lineas" });


        //     }

        //     if (finalizado != true)
        //     {



        //         BackgroundJob.Schedule(() => _contenedorTrabajo.csexsw_coustumer.lineas(rma.CSEXSW_Rma, acttion, invoice, seq, qty, coustumer, idRMA, code, unit, checkcar, loc, inicio, null),
        //TimeSpan.FromSeconds(10));



        //         return Json(new { data = "Lineas creadas" });

        //     }


        //     return Json(new { data = "Terminado" });


        // }

        public string get_cus_name(string id)
        {
            string cli = string.Empty;
            if (_500Db.arcusfil_sql.Any(s => s.cus_no.Trim() == id.Trim()))
            {
                cli = _500Db.arcusfil_sql.Where(s => s.cus_no.Trim() == id.Trim()).FirstOrDefault().cus_name.Trim();
            }
            return cli;
        }
        public IActionResult ExportarExcel()
        {
            string excelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";



            //var productos = _context2.CSEXSW_Rma.Select(x => new { Rma_request = x.Rmarequest,Customer= x.Customer, x.Car,Approved=x.date_approved.Value.ToString("MM/dd/yy"), RMA = x.turno, Where_built = x.Wherebuilt, Total_rma_values = x.Totalrmavalues, x.Sumbit, x.Status, Rma_type_of_request = x.Rmatypeofrequest, x.Preparado, x.Date, x.Description, Customer_po = x.Customerpo, Customer_complait = x.Customercomplait, x.Approver }).AsNoTracking().ToList();
            //var productos = _context2.CSEXSW_Rma.Select(x => new { Rma_request = x.Rmarequest, x.Car, RMA = x.turno, Where_built = x.Wherebuilt, Total_rma_values = x.Totalrmavalues, x.Sumbit, x.Status, Rma_type_of_request = x.Rmatypeofrequest, x.Preparado, x.Date, x.Description, Customer_po = x.Customerpo, Customer_complait = x.Customercomplait, x.Customer, x.Approver }).AsNoTracking().ToList();
            var productos = _m10Db.csexsw_coustumer.Include(r => r.CSEXSW_Rma).Select(x => new { Rma_request = x.CSEXSW_Rma.Rmarequest, Part_Number = x.Coustumer, Qty = x.Qty, Valor = x.Qty * x.Unit, cus_no = x.CSEXSW_Rma.Customer, x.Car, Approved = x.CSEXSW_Rma.date_approved.Value.ToString("MM/dd/yy"), RMA = x.CSEXSW_Rma.turno, Where_built = x.CSEXSW_Rma.Wherebuilt, Total_rma_values = x.CSEXSW_Rma.Totalrmavalues, x.CSEXSW_Rma.Sumbit, x.CSEXSW_Rma.Status, Rma_type_of_request = x.CSEXSW_Rma.Rmatypeofrequest, x.CSEXSW_Rma.Preparado, x.CSEXSW_Rma.Date, x.CSEXSW_Rma.Description, Customer_po = x.CSEXSW_Rma.Customerpo, Customer_complait = x.CSEXSW_Rma.Customercomplait, x.CSEXSW_Rma.Approver }).ToList();
            productos = productos.OrderByDescending(r => r.Date).ToList();


            using (var libro = new ExcelPackage())
            {
                string rutaPrincipal = _hostingEnvironment.WebRootPath;
                var worksheet = libro.Workbook.Worksheets.Add("RMARequest");

                var excelImage = worksheet.Drawings.AddPicture("My Logo", Path.Combine(rutaPrincipal, @"aio2.jpg"));

                //add the image to row 20, column E
                excelImage.SetPosition(0, 0, 0, 0);

                worksheet.Cells["A4"].LoadFromCollection(productos, PrintHeaders: true);
                for (var col = 1; col < productos.Count + 1; col++)
                {

                    worksheet.Column(col).AutoFit();

                }

                // Agregar formato de tabla
                var tabla = worksheet.Tables.Add(new ExcelAddressBase(fromRow: 4, fromCol: 1, toRow: productos.Count + 4, toColumn: 19), "CSEXSW_RMA");
                tabla.ShowHeader = true;
                tabla.TableStyle = TableStyles.Light8;


                return File(libro.GetAsByteArray(), excelContentType, "RMARequest.xlsx");
            }
        }
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }
        [HttpGet]
        public IActionResult UpdateLinea(int id, string actionn, string loc, decimal qty, decimal price, decimal unitcost, string rcode, bool car)
        {
            var linea = _m10Db.csexsw_coustumer.Where(s => s.Id == id).FirstOrDefault();
            if (linea == null) return NotFound();
            using var requestLock = LockEditableRequest(linea.RmaId);
            linea.Action = actionn;
            linea.Loc = loc;
            linea.Qty = qty;
            linea.Cost = price;
            linea.Unit = unitcost;
            linea.Retur = rcode;
            linea.Car = car;
            int result = 0;
            _m10Db.Entry(linea).State = EntityState.Modified;
            result = _m10Db.SaveChanges();
            return Json(result > 0 ? true : false);

        }
        [HttpGet]
        public IActionResult UpdateRMA(int id, string where, string desc, string phone, string ext, string fax, float totalrma, string po, string contact, string type, string email, string comments, string reason)
        {
            using var requestLock = LockEditableRequest(id);
            var rma = _m10Db.CSEXSW_Rma.Where(S => S.Id == id).FirstOrDefault();
            rma.Wherebuilt = where;
            rma.Description = desc;
            rma.Phone = phone;
            rma.Ext = ext;
            rma.Fax = fax;
            rma.Totalrmavalues = double.Parse(totalrma.ToString("#.####"));
            rma.Customerpo = po;
            rma.Contact = contact;
            rma.Rmatypeofrequest = type.ToString();
            rma.Email = email;
            rma.Comment = comments;
            rma.reason = reason;
            _m10Db.Entry(rma).State = EntityState.Modified;
            var result = _m10Db.SaveChanges();
            return Json(result > 0 ? true : false);

        }

        [HttpGet]
        public async Task<IActionResult> RmaModalAsync(int id, string mode)
        {
            var partialView = "RmaDetailsModalView";
            if (id < 1 || string.IsNullOrWhiteSpace(mode))
            {
                return PartialView(partialView, new RmaViewModel());
            }

            var rma = _m10Db.CSEXSW_Rma
                .AsNoTracking()
                .FirstOrDefault(x => x.Id == id);

            if (rma == null)
            {
                return PartialView(partialView, new RmaViewModel());
            }
            var directory = Path.Combine(rootE, "RMA", rma.Rmarequest.Trim(), "Attachments");


            var viewModel = new RmaViewModel
            {
                Attachments = await _m10Db.CSEXSW_Attachmentrma
                     .AsNoTracking()
                     .Where(x => x.RmaId == rma.Id && x.AttachmentType == CSEXSW_Attachmentrma.RequestAttachmentType)
                     .Select(x => new RmaAttachmentViewModel
                     {
                         Id = x.Id,
                         FileName = x.DisplayName ?? x.Documento
                     }).ToListAsync(),
                Comments = rma.Comment,
                CompanyEmail = rma.Company,
                Complaint = rma.Customercomplait,
                Contact = rma.Contact,
                ContactEmail = rma.Email,
                CustomerId = rma.Customer,
                Date = Convert.ToDateTime(rma.Date),
                Description = rma.Description,
                ExtensionNumber = rma.Ext,
                Fax = rma.Fax,
                Lines = await _m10Db.csexsw_coustumer
                     .AsNoTracking()
                     .Where(x => x.CSEXSW_Rma == rma)
                     .Select(x => new RmaLineViewModel
                     {
                         Id = x.Id,
                         AuthorizedQuantity = (int)x.Qty,
                         GenerateCAR = x.Car,
                         InvoiceNumber = x.Invoice,
                         NoInvoice = x.Invoice == null || x.Invoice.Trim() == "" || x.Invoice.Trim() == "0",
                         PartNumber = x.Coustumer,
                         Price = x.Unit,
                         ReturnCode = x.Retur,
                         RmaRequestId = x.RmaId,
                         SelectedAction = x.Action,
                         SelectedLocation = x.Loc,
                         SequenceNumber = x.Seq,
                         UnitCost = x.Cost
                     }).ToListAsync(),
                PhoneNumber = rma.Phone,
                PoNumber = rma.Customerpo,
                RequestId = int.Parse(rma.Rmarequest),
                RequestStatus = RmaRequestStatusExtensions.FromDisplayString(rma.Status),
                SelectedBuildLocation = rma.Wherebuilt,
                SelectedReason = rma.reason,
                SelectedRequestType = rma.Rmatypeofrequest,
                ShipTo = rma.Ship_To,
                SubmitStatus = RmaSubmitStatusExtensions.FromDisplayString(rma.Sumbit)
            };


            return PartialView(partialView, viewModel);
        }
        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(int id)
        {

            var attachment = await _m10Db.CSEXSW_Attachmentrma
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (attachment == null)
            {
                return NotFound();
            }

            var rma = await _m10Db.CSEXSW_Rma
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == attachment.RmaId);

            if (rma == null)
            {
                return NotFound();
            }

            var filePath = Path.Combine(rootE, "RMA", rma.Rmarequest.Trim(), "Attachments", attachment.Documento);

            if (!System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            return PhysicalFile(filePath, "application/octet-stream", attachment.Documento);
        }
        [HttpGet]
        public IActionResult AddLineRow()
        {
            ViewData["Index"] = "__INDEX__";

            return PartialView("RmaItemEditableLine", new RmaLineViewModel());
        }

        private string GetReturnAddress(string location)
        {
            //var returnAddress = _context2.CSEXSW_ReturnAddress
            //    .AsNoTracking()
            //    .FirstOrDefault(x => x.Location == location);

            return location switch
            {
                "Endicott" =>
                    """
                        Amphenol Industrial Operations<br>
                        Attn: Lynette Lipski<br>
                        20 Valley St<br>
                        Endicott, NY 13760<br><br>
                        Use <strong>UPS acct# 1Z543W6Y</strong> and provide the tracking number as soon as it is available.
                    """,

                "Mesa" =>
                    """
                        Amphenol Industrial Operations<br>
                        Attn: Anahis Estrada<br>
                        1907 South Hobson Rd, Suite 109<br>
                        Mesa, AZ 85204<br><br>
                        Use <strong>FedEx acct# 202637684</strong> and provide the tracking number as soon as it is available.
                    """,
                _ =>
                    """
                        Arizona Warehouse and Distribution Center<br>
                        Attn: Benjamin Cervantes<br>
                        482 N Mariposa Rd, Warehouse A<br>
                        Nogales, AZ 85621<br><br>
                        Use <strong>FedEx acct# 523385704</strong> and provide the tracking number as soon as it is available.
                    """
            };
        }

        #region LLAMADAS A LA API
        [HttpGet]
        //RMA
        public IActionResult GetAllrma()
        {
            String cadena = User.Identity.Name;
            string delimitador = @"\";
            string[] valores = cadena.Split(delimitador);
            string usuario = valores[1];


            string var = _contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim());

            usuario = var.Trim();

            //var rmas = _contenedorTrabajo.CSEXSW_Rma.GetAll().OrderByDescending(a => a.Date);
            List<CSEXSW_Rma_ViewModel> rmas = _contenedorTrabajo.CSEXSW_Rma.GetRMAListData();

            //var rmas = _context2.csexsw_coustumer.Include(r => r.CSEXSW_Rma).Where(a=>a.CSEXSW_Rma.Id >0).OrderByDescending(r => r.CSEXSW_Rma.Date );

            var customerServiceManagerId = GetAssignedRoleEmployeeNumber(RmaRoles.CustomerServiceManager);
            var customerServiceSupervisorId = GetAssignedRoleEmployeeNumber(RmaRoles.CustomerServiceSupervisor);
            var hasItBypassRole = HasItBypassRole(usuario);
            var hasEmployeeId = int.TryParse(usuario, out var currentEmployeeId);
            var routing = new RmaApprovalRouting(_m10Db);
            var canManageOtherTrackingNumbers = hasEmployeeId
                && (routing.HasActiveRoleAssignment(currentEmployeeId, RmaRoles.CustomerServiceManager)
                    || routing.HasActiveRoleAssignment(currentEmployeeId, RmaRoles.CustomerServiceSupervisor)
                    || routing.HasActiveRoleAssignment(currentEmployeeId, RmaRoles.IT));
            var canCancelAnyRequest = RmaWithdrawalPolicy.CanCancelAnyRequest(
                User.Identity?.Name?.Split('\\').LastOrDefault(), usuario,
                customerServiceManagerId, hasItBypassRole, customerServiceSupervisorId);
            foreach (var rma in rmas)
            {
                rma.CanGenerateOrderForCurrentUser = CanGenerateOrderForRequest(rma.res_id);
                rma.CanEditTrackingNumber = hasEmployeeId
                    && (rma.res_id == currentEmployeeId || canManageOtherTrackingNumbers)
                    && rma.Status == RmaRequestStatus.Approved.ToDisplayString()
                    && rma.Sumbit == RmaSubmitStatus.Submitted.ToDisplayString()
                    && !rma.CanGenerateOrder
                    && string.IsNullOrWhiteSpace(rma.OrderNumber);
            }
            return Json(new { data = rmas, resid = usuario, canCancelAnyRequest });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(52_428_800)]
        public async Task<IActionResult> SaveTrackingNumber(
            int requestId,
            string trackingNumber,
            List<IFormFile> proofFiles,
            List<int> removedProofAttachmentIds)
        {
            var normalizedTrackingNumber = trackingNumber?.Trim();
            if (requestId <= 0)
                return BadRequest(new { success = false, message = "The RMA request is invalid." });
            if (string.IsNullOrWhiteSpace(normalizedTrackingNumber))
                return BadRequest(new { success = false, message = "Enter a tracking number." });
            if (normalizedTrackingNumber.Length > 100)
                return BadRequest(new { success = false, message = "Tracking numbers must be 100 characters or fewer." });

            using var requestLock = new RmaApprovalLock(_m10Db, requestId);
            var rma = await _m10Db.CSEXSW_Rma.FirstOrDefaultAsync(x => x.Id == requestId);
            if (rma is null)
                return NotFound(new { success = false, message = "The RMA request could not be found." });

            var username = User.Identity?.Name?.Split('\\').LastOrDefault();
            var employeeIdValue = string.IsNullOrWhiteSpace(username)
                ? null
                : _contenedorTrabajo.csexsw_dibujo.usuario(username.Trim());
            if (!int.TryParse(employeeIdValue, out var currentEmployeeId))
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { success = false, message = "Your user account is not authorized to update tracking numbers." });

            if (!CanManageTrackingForRequest(rma, currentEmployeeId))
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { success = false, message = "Only the requester, Customer Service manager or supervisor, or IT can update this tracking number." });

            if (rma.Status != RmaRequestStatus.Approved.ToDisplayString()
                || rma.Sumbit != RmaSubmitStatus.Submitted.ToDisplayString())
                return Conflict(new { success = false, message = "A tracking number can be entered after the RMA is approved." });

            var rmaNumber = rma.turno?.Trim();
            if (!string.IsNullOrWhiteSpace(rmaNumber))
            {
                var orderExists = await _500Db.OEORDHDR_SQL.AsNoTracking()
                    .AnyAsync(x => x.RmaNo.Trim() == rmaNumber);
                if (orderExists)
                    return Conflict(new { success = false, message = "Tracking numbers can no longer be changed after an order is generated." });

                var receivedQuantities = await _500Db.OERDTFIL_SQL.AsNoTracking()
                    .Where(x => x.rma_no.Trim() == rmaNumber)
                    .Select(x => x.RmaQtyRtnActual)
                    .ToListAsync();
                if (receivedQuantities.Count > 0 && receivedQuantities.All(x => x > 0))
                    return Conflict(new { success = false, message = "Tracking numbers can no longer be changed once the RMA is ready for order generation." });
            }

            proofFiles ??= [];
            removedProofAttachmentIds ??= [];
            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { ".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff" };
            if (proofFiles.Any(file => file.Length > 15 * 1024 * 1024))
                return BadRequest(new { success = false, message = "Each proof of delivery file must be 15 MB or smaller." });
            if (proofFiles.Any(file => file.Length > 0 && !allowedExtensions.Contains(Path.GetExtension(file.FileName))))
                return BadRequest(new { success = false, message = "Proof of delivery files must be PDF or image files (PNG, JPG, or TIFF)." });
            if (proofFiles.Any(file => Path.GetFileName(file.FileName).Trim().Length > 255))
                return BadRequest(new { success = false, message = "File names must be 255 characters or fewer." });

            var proofAttachments = await _m10Db.CSEXSW_Attachmentrma
                .Where(x => x.RmaId == rma.Id
                    && x.AttachmentType == CSEXSW_Attachmentrma.ProofOfDeliveryAttachmentType)
                .ToListAsync();
            var previousTrackingNumber = rma.TrackingNumber?.Trim();
            var attachmentsToRemove = proofAttachments
                .Where(x => removedProofAttachmentIds.Contains(x.Id))
                .ToList();
            var addedProofFiles = proofFiles.Where(x => x.Length > 0).ToList();
            var trackingChanged = !string.Equals(previousTrackingNumber, normalizedTrackingNumber, StringComparison.Ordinal);
            var proofChanged = addedProofFiles.Count > 0 || attachmentsToRemove.Count > 0;
            var directory = Path.Combine(rootE, "RMA", rma.Rmarequest.Trim(), "Attachments");
            var createdFiles = new List<string>();
            try
            {
                foreach (var file in addedProofFiles)
                {
                    Directory.CreateDirectory(directory);
                    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
                    var storedFileName = $"{Guid.NewGuid():N}{extension}";
                    var path = Path.Combine(directory, storedFileName);
                    await using (var stream = new FileStream(path, FileMode.CreateNew))
                        await file.CopyToAsync(stream);
                    createdFiles.Add(path);

                    _m10Db.CSEXSW_Attachmentrma.Add(new CSEXSW_Attachmentrma
                    {
                        RmaId = rma.Id,
                        Documento = storedFileName,
                        DisplayName = Path.GetFileName(file.FileName).Trim(),
                        AttachmentType = CSEXSW_Attachmentrma.ProofOfDeliveryAttachmentType
                    });
                }

                rma.TrackingNumber = normalizedTrackingNumber;
                _m10Db.CSEXSW_Attachmentrma.RemoveRange(attachmentsToRemove);
                await _m10Db.SaveChangesAsync();
            }
            catch
            {
                foreach (var path in createdFiles)
                    if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                throw;
            }

            foreach (var attachment in attachmentsToRemove)
            {
                var path = Path.Combine(directory, attachment.Documento);
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }

            if (trackingChanged || proofChanged)
            {
                var routing = new RmaApprovalRouting(_m10Db);
                Approver recipient;
                try
                {
                    recipient = routing.GetApprover(RmaRoles.QualityManager, rma.Wherebuilt);
                }
                catch (InvalidOperationException ex)
                {
                    _logger.LogWarning(ex,
                        "No active QM assignment for build location {BuildLocation}; routing RMA update notification to PM. Request={Request}",
                        rma.Wherebuilt, rma.Rmarequest);
                    try
                    {
                        recipient = routing.GetApprover(RmaRoles.PlantManager, rma.Wherebuilt);
                    }
                    catch (InvalidOperationException pmException)
                    {
                        _logger.LogError(pmException,
                            "No active QM or PM assignment for build location {BuildLocation}. RMA update notification was not sent. Request={Request}",
                            rma.Wherebuilt, rma.Rmarequest);
                        return Json(new { success = true, message = "Tracking number and proof of delivery saved, but no QM or PM recipient is configured for the build location." });
                    }
                }

                if (!string.IsNullOrWhiteSpace(recipient.Email))
                {
                    var changeRows = new List<string>();
                    if (trackingChanged)
                        changeRows.Add($"""
                            <tr>
                                <td style="padding:12px 14px;border-bottom:1px solid #e5edf5;color:#526579;font-size:14px;width:34%;">Return tracking</td>
                                <td style="padding:12px 14px;border-bottom:1px solid #e5edf5;color:#17324d;font-size:15px;font-weight:700;">{System.Net.WebUtility.HtmlEncode(normalizedTrackingNumber)}</td>
                            </tr>
                            """);
                    if (proofChanged)
                    {
                        var addedNames = addedProofFiles.Select(x => System.Net.WebUtility.HtmlEncode(Path.GetFileName(x.FileName).Trim()));
                        var removedNames = attachmentsToRemove.Select(x => System.Net.WebUtility.HtmlEncode(x.DisplayName ?? x.Documento));
                        var details = addedNames.Concat(removedNames).ToList();
                        var proofSummary = details.Count == 0
                            ? "Proof of delivery files were updated."
                            : string.Join("<br>", details);
                        changeRows.Add($"""
                            <tr>
                                <td style="padding:12px 14px;color:#526579;font-size:14px;vertical-align:top;">Proof of delivery</td>
                                <td style="padding:12px 14px;color:#17324d;font-size:14px;line-height:1.6;">{proofSummary}</td>
                            </tr>
                            """);
                    }

                    await _emailService.SendInternalNotification(
                        $"RMA {rma.Rmarequest} | Shipping information updated",
                        "Shipping information updated",
                        $"RMA #{System.Net.WebUtility.HtmlEncode(rma.Rmarequest)}",
                        $"""
                        <p style="margin:0 0 18px;color:#526579;font-family:Arial,Helvetica,sans-serif;font-size:15px;line-height:1.6;">
                            The return shipment details for this RMA have been updated:
                        </p>
                        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="border:1px solid #dce7f1;border-radius:6px;border-collapse:separate;background-color:#f8fbfe;">
                            {string.Join("", changeRows)}
                        </table>
                        <p style="margin:18px 0 0;color:#718096;font-family:Arial,Helvetica,sans-serif;font-size:13px;line-height:1.5;">
                            This is an automated update from the RMA system.
                        </p>
                        """,
                        new EmailAddress(recipient.Email));
                }
                else
                {
                    _logger.LogWarning("QM/PM assignment {RecipientId} has no email. RMA update notification was not sent. Request={Request}",
                        recipient.Id, rma.Rmarequest);
                }
            }

            return Json(new { success = true, message = "Tracking number and proof of delivery saved." });
        }

        [HttpGet]
        public async Task<IActionResult> GetShipmentTracking(int requestId, string? trackingNumber, CancellationToken cancellationToken)
        {
            if (requestId <= 0) return BadRequest(new { message = "The RMA request is invalid." });

            var rma = await _m10Db.CSEXSW_Rma.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == requestId, cancellationToken);
            if (rma is null) return NotFound();
            if (rma.Status != RmaRequestStatus.Approved.ToDisplayString()
                || rma.Sumbit != RmaSubmitStatus.Submitted.ToDisplayString())
                return StatusCode(StatusCodes.Status403Forbidden);

            var numberToTrack = string.IsNullOrWhiteSpace(trackingNumber)
                ? rma.TrackingNumber?.Trim() ?? string.Empty
                : trackingNumber.Trim();
            if (string.IsNullOrWhiteSpace(numberToTrack) || numberToTrack.Length > 100 || numberToTrack == "-")
                return BadRequest(new { message = "Enter a valid tracking number." });

            var carrier = rma.Wherebuilt?.Trim().ToUpperInvariant() switch
            {
                "ENDICOTT" => Carrier.UPS,
                "NOGALES" or "MESA" => Carrier.FedEx,
                _ => (Carrier?)null
            };
            if (carrier is null)
                return BadRequest(new { message = "The carrier could not be determined for this build location." });

            try
            {
                var result = await _trackingService.TrackShipmentAsync(
                    numberToTrack, carrier.Value, cancellationToken);
                return Json(new
                {
                    carrier = carrier.Value.ToDisplayString(),
                    requestNumber = rma.Rmarequest,
                    tracking = result
                });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Shipment tracking lookup failed for RMA request {RequestId}.", requestId);
                return StatusCode(StatusCodes.Status502BadGateway,
                    new { message = "The carrier could not return tracking information right now. Please try again." });
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Shipment tracking lookup timed out for RMA request {RequestId}.", requestId);
                return StatusCode(StatusCodes.Status504GatewayTimeout,
                    new { message = "The carrier tracking request timed out. Please try again." });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetTrackingProofAttachments(int requestId)
        {
            var rma = await _m10Db.CSEXSW_Rma.AsNoTracking().FirstOrDefaultAsync(x => x.Id == requestId);
            if (rma is null) return NotFound();

            var employeeIdValue = GetCurrentEmployeeNumber();
            if (!int.TryParse(employeeIdValue, out var employeeId)
                || !CanManageTrackingForRequest(rma, employeeId)
                || rma.Status != RmaRequestStatus.Approved.ToDisplayString()
                || rma.Sumbit != RmaSubmitStatus.Submitted.ToDisplayString()
                || await IsOrderGenerationReadyAsync(rma))
                return StatusCode(StatusCodes.Status403Forbidden);

            var attachments = await _m10Db.CSEXSW_Attachmentrma.AsNoTracking()
                .Where(x => x.RmaId == requestId
                    && x.AttachmentType == CSEXSW_Attachmentrma.ProofOfDeliveryAttachmentType)
                .OrderBy(x => x.Id)
                .Select(x => new { id = x.Id, fileName = x.DisplayName ?? x.Documento })
                .ToListAsync();
            return Json(new { attachments });
        }

        [HttpGet]
        public async Task<IActionResult> GetDeliveryProof(int requestId)
        {
            var rma = await _m10Db.CSEXSW_Rma.AsNoTracking().FirstOrDefaultAsync(x => x.Id == requestId);
            if (rma is null) return NotFound();
            if (rma.Status != RmaRequestStatus.Approved.ToDisplayString()
                || rma.Sumbit != RmaSubmitStatus.Submitted.ToDisplayString()
                || string.IsNullOrWhiteSpace(rma.TrackingNumber)
                || rma.TrackingNumber.Trim() == "-")
                return StatusCode(StatusCodes.Status403Forbidden);

            var attachments = await _m10Db.CSEXSW_Attachmentrma.AsNoTracking()
                .Where(x => x.RmaId == requestId
                    && x.AttachmentType == CSEXSW_Attachmentrma.ProofOfDeliveryAttachmentType)
                .OrderBy(x => x.Id)
                .Select(x => new { id = x.Id, fileName = x.DisplayName ?? x.Documento })
                .ToListAsync();
            return Json(new { attachments });
        }

        [HttpGet]
        public async Task<IActionResult> ViewDeliveryProofAttachment(int id)
        {
            var attachment = await _m10Db.CSEXSW_Attachmentrma.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id
                    && x.AttachmentType == CSEXSW_Attachmentrma.ProofOfDeliveryAttachmentType);
            if (attachment is null) return NotFound();

            var rma = await _m10Db.CSEXSW_Rma.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == attachment.RmaId);
            if (rma is null
                || rma.Status != RmaRequestStatus.Approved.ToDisplayString()
                || rma.Sumbit != RmaSubmitStatus.Submitted.ToDisplayString()
                || string.IsNullOrWhiteSpace(rma.TrackingNumber)
                || rma.TrackingNumber.Trim() == "-")
                return StatusCode(StatusCodes.Status403Forbidden);

            var path = Path.Combine(rootE, "RMA", rma.Rmarequest.Trim(), "Attachments", attachment.Documento);
            if (!System.IO.File.Exists(path)) return NotFound();
            var contentType = Path.GetExtension(attachment.Documento).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".tif" or ".tiff" => "image/tiff",
                _ => "application/octet-stream"
            };
            var displayName = Path.GetFileName(attachment.DisplayName ?? attachment.Documento);
            Response.Headers["Content-Disposition"] = $"inline; filename*=UTF-8''{Uri.EscapeDataString(displayName)}";
            return PhysicalFile(path, contentType, null, enableRangeProcessing: true);
        }

        private bool CanManageTrackingForRequest(CSEXSW_Rma rma, int employeeId)
        {
            if (rma.res_id == employeeId) return true;
            var routing = new RmaApprovalRouting(_m10Db);
            return routing.HasActiveRoleAssignment(employeeId, RmaRoles.CustomerServiceManager)
                || routing.HasActiveRoleAssignment(employeeId, RmaRoles.CustomerServiceSupervisor)
                || routing.HasActiveRoleAssignment(employeeId, RmaRoles.IT);
        }

        private string GetCurrentEmployeeNumber()
        {
            var username = User.Identity?.Name?.Split('\\').LastOrDefault();
            return string.IsNullOrWhiteSpace(username)
                ? null
                : _contenedorTrabajo.csexsw_dibujo.usuario(username.Trim());
        }

        private async Task<bool> IsOrderGenerationReadyAsync(CSEXSW_Rma rma)
        {
            if (rma.Status != RmaRequestStatus.Approved.ToDisplayString()
                || rma.Sumbit != RmaSubmitStatus.Submitted.ToDisplayString()) return false;
            var rmaNumber = rma.turno?.Trim();
            if (string.IsNullOrWhiteSpace(rmaNumber)) return false;
            if (await _500Db.OEORDHDR_SQL.AsNoTracking().AnyAsync(x => x.RmaNo.Trim() == rmaNumber))
                return true;
            var quantities = await _500Db.OERDTFIL_SQL.AsNoTracking()
                .Where(x => x.rma_no.Trim() == rmaNumber)
                .Select(x => x.RmaQtyRtnActual)
                .ToListAsync();
            return quantities.Count > 0 && quantities.All(x => x > 0);
        }

        [HttpPut]
        public async Task<IActionResult> Apruebo(int id)
        {
            try
            {
                using var requestLock = LockPendingApproval(id);
                var username = User.Identity?.Name?.Split('\\').LastOrDefault();
                var userId = string.IsNullOrWhiteSpace(username)
                    ? null : _contenedorTrabajo.csexsw_dibujo.usuario(username);
                await CompleteApproval(null, id, userId, false);
            }
            catch (ApprovalStateChangedException)
            {
                return Conflict(new { success = false, message = ApprovalStateChangedMessage });
            }

            return Json(new { success = true, message = "Approved RMA" });

        }

        [HttpPut]
        public IActionResult Rechazo(int id)
        {
            try
            {
                using var requestLock = LockPendingApproval(id);

                _contenedorTrabajo.CSEXSW_Rma.UpdateRechazo(id);
                _contenedorTrabajo.Save();
            }
            catch (ApprovalStateChangedException)
            {
                return Conflict(new { success = false, message = ApprovalStateChangedMessage });
            }

            return Json(new { success = true, message = "Approved RMA" });

        }
        //control rma
        [HttpGet]
        public IActionResult GetAllrma2()
        {
            String cadena = User.Identity.Name;
            string delimitador = @"\";
            string[] valores = cadena.Split(delimitador);
            string usuario = valores[1];

            int userId = int.Parse(_contenedorTrabajo.csexsw_dibujo.usuario(usuario.Trim()));

            List<CSEXSW_Rma> info = [];
            if (HasItBypassRole(userId.ToString()))
            {
                info.AddRange(_contenedorTrabajo.CSEXSW_Rma
                   .GetAll(a =>
                        a.Status == RmaRequestStatus.Pending.ToDisplayString() &&
                        (a.Sumbit == RmaSubmitStatus.Submitted.ToDisplayString()
                            || a.Sumbit == RmaSubmitStatus.CsReviewRequired.ToDisplayString())
                   ).OrderByDescending(a => a.Date));
            }
            else
            {
                info.AddRange(_contenedorTrabajo.CSEXSW_Rma
                   .GetAll(a =>
                        a.Status == RmaRequestStatus.Pending.ToDisplayString() &&
                        (a.Sumbit == RmaSubmitStatus.Submitted.ToDisplayString()
                            || a.Sumbit == RmaSubmitStatus.CsReviewRequired.ToDisplayString()) &&
                        a.res_id_approver == userId
                   ).OrderByDescending(a => a.Date));
            }

            return Json(new { data = info });

        }
        [HttpGet]
        public IActionResult GetDetalles(int id, string fecha)
        {


            return Json(new { data = _contenedorTrabajo.CSEXSW_Rma.GetAll(a => a.Id == id).OrderByDescending(a => a.Date) });
        }

        [HttpGet]
        public IActionResult GetDocument(int id, string fecha)
        {
            string rmano = string.Empty;
            if (_m10Db.CSEXSW_Rma.Any(s => s.Id == id))
            {
                rmano = _m10Db.CSEXSW_Rma.Where(s => s.Id == id).FirstOrDefault().Rmarequest;
            }

            return Json(new { data = _contenedorTrabajo.CSEXSW_Attachmentrma.GetAll(a => a.RmaId == id), rmano = rmano });
        }
        [HttpGet]
        public IActionResult comments(int id)
        {

            var data = new { data = _contenedorTrabajo.CSEXSW_Rma.GetAll(a => a.Id == id).Select(a => a.Comment) };
            return Json(data);
        }
        [HttpGet]
        public IActionResult GetAllitem()
        {


            return Json(new { data = _500Db.imitmidx_sql });
        }

        [HttpDelete]
        public IActionResult Deletedocument(int id)
        {


            var articuloDesdeDb = _contenedorTrabajo.CSEXSW_Attachmentrma.Get(id);
            if (articuloDesdeDb == null) return NotFound();
            if (articuloDesdeDb.AttachmentType != CSEXSW_Attachmentrma.RequestAttachmentType)
                return NotFound();
            using var requestLock = LockEditableRequest(articuloDesdeDb.RmaId);
            string rutaDirectorioPrincipal = _hostingEnvironment.WebRootPath;

            var ruta = @"\documents\documents\rma\" + articuloDesdeDb.Documento;
            var rutaImagen = Path.Combine(rutaDirectorioPrincipal, ruta.TrimStart('\\'));

            if (System.IO.File.Exists(rutaImagen))
            {
                System.IO.File.Delete(rutaImagen);
            }
            var objFromDb = _contenedorTrabajo.CSEXSW_Attachmentrma.Get(id);
            if (objFromDb == null)
            {
                return Json(new { success = false, message = "Error deleting    document" });
            }

            _contenedorTrabajo.CSEXSW_Attachmentrma.Remove(objFromDb);
            _contenedorTrabajo.Save();
            return Json(new { success = true, message = "Document deleted successfully" });
        }
        [HttpDelete]
        public IActionResult Delete(int id)
        {
            return Json(new
            {
                success = false,
                message = "RMA requests are retained for audit. Cancel the request instead."
            });
        }

        [HttpPost]
        public IActionResult GetGeneratedOrderNumber(int id)
        {
            try
            {
                var rma = id > 0 ? _m10Db.CSEXSW_Rma.AsNoTracking().FirstOrDefault(s => s.Id == id) : null;
                if (rma == null)
                {
                    return Json(new { message = "Could not find record", orderNumber = "", wasSuccessful = false });
                }
                if (!CanGenerateOrderForRequest(rma))
                    return StatusCode(StatusCodes.Status403Forbidden, new { wasSuccessful = false, message = "Only the requester, Customer Service manager or supervisor, or an IT user can generate this order." });
                var rmano = rma.turno;

                var existingOrder = _500Db.OEORDHDR_SQL
                    .AsNoTracking()
                    .Where(o => o.RmaNo.Trim() == rmano.Trim())
                    .FirstOrDefault();

                if (existingOrder is null) return Json(new { message = "Order has not been generated", orderNumber = "", wasSuccessful = true });

                return Json(new { message = "An order number has been already been generated for this RMA", orderNumber = existingOrder.OrdNo.Trim(), wasSuccessful = true });
            }
            catch (Exception)
            {
                return Json(new { message = "An unexpected error ocurred", orderNumber = "", wasSuccessful = false });
            }
        }
        #endregion

    }
}
