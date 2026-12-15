using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using MISReports_Api.DAL.CustomerDetails;
using MISReports_Api.Models.CustomerDetails;
using MISReports_Api.Services.CustomerDetails;
using Newtonsoft.Json;

namespace MISReports_Api.Controllers
{
    //Request Entry
    [RoutePrefix("api/customerdetails")]
    public class CustomerDetailsController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly PaymentInquiryDao _paymentInquiryDao;

        public CustomerDetailsController()
        {
            _paymentInquiryDao = new PaymentInquiryDao();
        }

        [HttpGet]
        [Route("write-off-records")]
        public IHttpActionResult GetWriteOffRecords([FromUri] string areaCode = null)
        {
            if (string.IsNullOrWhiteSpace(areaCode)) return BadRequest("Select an area.");

            try
            {
                var records = new WriteOffRecordsDao().GetRecords(areaCode.Trim());
                if (records == null)
                    return Content(HttpStatusCode.NotFound, new { errorMessage = "No province billing server was found for the selected area." });

                return Ok(new { data = records, errorMessage = (string)null });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Write Off Records query failed.");
                return Content(HttpStatusCode.ServiceUnavailable, new { errorMessage = "Unable to retrieve write-off records for the selected area." });
            }
        }

        [HttpPost]
        [Route("customer-information/months")]
        public Task<IHttpActionResult> GetCustomerInformationMonths(
            [FromBody] CustomerInformationRequest request, CancellationToken cancellationToken)
        {
            return RunCustomerInformationRequest(request, false, cancellationToken);
        }

        [HttpPost]
        [Route("customer-information/report")]
        public Task<IHttpActionResult> GetCustomerInformationReport(
            [FromBody] CustomerInformationRequest request, CancellationToken cancellationToken)
        {
            return RunCustomerInformationRequest(request, true, cancellationToken);
        }

        private async Task<IHttpActionResult> RunCustomerInformationRequest(
            CustomerInformationRequest request, bool includeReport, CancellationToken cancellationToken)
        {
            string account = request?.AcctNo?.Trim();
            if (account == null || account.Length != 10 || account.Any(digit => digit < '0' || digit > '9'))
                return BadRequest("Enter a 10-digit account number.");

            if (!ModelState.IsValid)
                return BadRequest("The request contains invalid values.");

            if (includeReport && (!request.FbillCycle.HasValue || !request.TbillCycle.HasValue ||
                request.FbillCycle.Value <= 0 || request.TbillCycle.Value <= 0 ||
                request.FbillCycle.Value > request.TbillCycle.Value))
            {
                return BadRequest("Select a valid From month and To month in chronological order.");
            }

            try
            {
                var service = new CustomerInformationService();
                string customerType = await service.ValidateAccount(account, cancellationToken);
                if (customerType == null)
                    return Content(HttpStatusCode.NotFound, new { errorMessage = "Account number was not found." });

                if (!includeReport)
                {
                    var months = await service.GetMonths(account, customerType, cancellationToken);
                    return Ok(new { data = new { customerType, months }, errorMessage = (string)null });
                }

                string format = string.IsNullOrWhiteSpace(request.ReportFormat) ? null : request.ReportFormat.Trim();
                if (!CustomerInformationService.SupportsFormat(customerType, format))
                    return BadRequest("Select a report format for this customer type.");

                var data = await service.GetReport(account, customerType, request.FbillCycle.Value,
                    request.TbillCycle.Value, format, cancellationToken);
                return Ok(new { data, errorMessage = (string)null });
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return Content(HttpStatusCode.GatewayTimeout, new { errorMessage = "The billing service timed out. Please try again." });
            }
            catch (InvalidOperationException ex)
            {
                logger.Error(ex, "Customer Information billing service configuration is invalid");
                return Content(HttpStatusCode.ServiceUnavailable, new { errorMessage = "The billing service is unavailable." });
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is JsonException)
            {
                logger.Error(ex, "Customer Information billing service request failed");
                return Content(HttpStatusCode.BadGateway, new { errorMessage = "The billing service could not retrieve the requested data." });
            }
            catch (Exception ex) when (ex is DbException || ex is DataException)
            {
                logger.Error(ex, "Customer Information billing query failed");
                return Content(HttpStatusCode.ServiceUnavailable, new { errorMessage = "Could not retrieve customer information from the billing database." });
            }
        }

        /// <summary>GET api/customerdetails/latest-update-times</summary> 
        /// Latest Update Times of Servers
        [HttpGet]
        [Route("latest-update-times")]
        public IHttpActionResult GetLatestUpdateTimes()
        {
            try
            {
                if (!_paymentInquiryDao.TestConnection(out string connError))
                {
                    return Ok(new { data = (object)null, errorMessage = "Database connection failed.", errorDetails = connError });
                }

                var data = _paymentInquiryDao.GetLatestUpdateTimes();

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetLatestUpdateTimes failed");
                return Ok(new { data = (object)null, errorMessage = "Cannot get latest update times.", errorDetails = ex.Message });
            }
        }

        /// <summary>POST api/customerdetails/payment-full-report</summary> 
        /// Individual Payments
        [HttpPost]
        [Route("payment-full-report")]
        public IHttpActionResult GetPaymentFullReport([FromBody] PaymentInquiryRequest request)
        {
            try
            {
                if (!_paymentInquiryDao.TestConnection(out string connError))
                {
                    return Ok(new { data = (object)null, errorMessage = "Database connection failed.", errorDetails = connError });
                }

                var data = _paymentInquiryDao.GetFullReport(request);

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetPaymentFullReport failed. request={@request}", request);
                return Ok(new { data = (object)null, errorMessage = "Cannot get payment full report.", errorDetails = ex.Message });
            }
        }

        #region POS Counter Collection Breakup

        /// <summary>GET api/customerdetails/pos-provinces</summary>
        [HttpGet]
        [Route("pos-provinces")]
        public IHttpActionResult GetProvinces()
        {
            try
            {
                if (!_paymentInquiryDao.TestConnection(out string connError))
                {
                    return Ok(new { data = (object)null, errorMessage = "Database connection failed.", errorDetails = connError });
                }

                var data = _paymentInquiryDao.GetProvinces();

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetProvinces failed");
                return Ok(new { data = (object)null, errorMessage = "Cannot get provinces.", errorDetails = ex.Message });
            }
        }

        /// <summary>GET api/customerdetails/pos-areas?provCode={provCode}</summary>
        [HttpGet]
        [Route("pos-areas")]
        public IHttpActionResult GetAreas([FromUri] string provCode)
        {
            try
            {
                if (!_paymentInquiryDao.TestConnection(out string connError))
                {
                    return Ok(new { data = (object)null, errorMessage = "Database connection failed.", errorDetails = connError });
                }

                var data = _paymentInquiryDao.GetAreas(provCode);

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetAreas failed. provCode={provCode}", provCode);
                return Ok(new { data = (object)null, errorMessage = "Cannot get areas.", errorDetails = ex.Message });
            }
        }

        /// <summary>GET api/customerdetails/pos-counters?provCode={provCode}</summary>
        [HttpGet]
        [Route("pos-counters")]
        public IHttpActionResult GetCounters([FromUri] string provCode)
        {
            try
            {
                if (!_paymentInquiryDao.TestConnection(out string connError))
                {
                    return Ok(new { data = (object)null, errorMessage = "Database connection failed.", errorDetails = connError });
                }

                var data = _paymentInquiryDao.GetCounters(provCode);

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetCounters failed. provCode={provCode}", provCode);
                return Ok(new { data = (object)null, errorMessage = "Cannot get counters.", errorDetails = ex.Message });
            }
        }

        /// <summary>POST api/customerdetails/pos-collection-breakup</summary>
        [HttpPost]
        [Route("pos-collection-breakup")]
        public IHttpActionResult GetPOSCollectionBreakup([FromBody] POSCounterCollectionRequest request)
        {
            try
            {
                if (!_paymentInquiryDao.TestConnection(out string connError))
                {
                    return Ok(new { data = (object)null, errorMessage = "Database connection failed.", errorDetails = connError });
                }

                var data = _paymentInquiryDao.GetPOSCounterCollectionBreakup(request);

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetPOSCollectionBreakup failed. request={@request}", request);
                return Ok(new { data = (object)null, errorMessage = "Cannot get POS counter collection breakup.", errorDetails = ex.Message });
            }
        }

        /// <summary>GET api/customerdetails/pos-pay-modes</summary>
        [HttpGet]
        [Route("pos-pay-modes")]
        public IHttpActionResult GetPayModes()
        {
            try
            {
                if (!_paymentInquiryDao.TestConnection(out string connError))
                {
                    return Ok(new { data = (object)null, errorMessage = "Database connection failed.", errorDetails = connError });
                }

                var data = _paymentInquiryDao.GetPayModes();

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetPayModes failed");
                return Ok(new { data = (object)null, errorMessage = "Cannot get pay modes.", errorDetails = ex.Message });
            }
        }

        /// <summary>GET api/customerdetails/pos-bill-types</summary>
        [HttpGet]
        [Route("pos-bill-types")]
        public IHttpActionResult GetBillTypes()
        {
            try
            {
                var data = _paymentInquiryDao.GetBillTypes();

                return Ok(new
                {
                    data,
                    errorMessage = string.IsNullOrWhiteSpace(data.ErrorMessage) ? (string)null : data.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetBillTypes failed");
                return Ok(new { data = (object)null, errorMessage = "Cannot get bill types.", errorDetails = ex.Message });
            }
        }

        #endregion

        /// <summary>POST api/customerdetails/standing-order-report</summary>
        /// Standing Order (Automatic Bill Settlement Inquiry)
        [HttpPost]
        [Route("standing-order-report")]
        public IHttpActionResult GetStandingOrderReport([FromBody] StandingOrderRequest request)
        {
            try
            {
                if (request == null || string.IsNullOrWhiteSpace(request.AcctNo))
                {
                    return BadRequest("Account number is required.");
                }

                var dao = new StandingOrderDao();
                var result = dao.GetStandingOrderDetails(request.AcctNo);

                return Ok(new
                {
                    data = result,
                    errorMessage = string.IsNullOrWhiteSpace(result.ErrorMessage) ? (string)null : result.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetStandingOrderReport failed. request={@request}", request);
                return Ok(new { data = (object)null, errorMessage = "Cannot get standing order report.", errorDetails = ex.Message });
            }
        }

        /// <summary>POST api/customerdetails/bill-sms-inquiry</summary>
        /// Bill SMS Inquiry – Messages, Disconnection Notices & Payment Reminders
        [HttpPost]
        [Route("bill-sms-inquiry")]
        public IHttpActionResult GetBillSmsInquiry([FromBody] BillSmsInquiryRequest request)
        {
            try
            {
                if (request == null || string.IsNullOrWhiteSpace(request.AcctNumber))
                {
                    return BadRequest("Account number is required.");
                }

                var dao = new BillSmsInquiryDao();
                var result = dao.GetBillSmsInquiry(request.AcctNumber);

                return Ok(new
                {
                    data = result,
                    errorMessage = string.IsNullOrWhiteSpace(result.ErrorMessage) ? (string)null : result.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetBillSmsInquiry failed. request={@request}", request);
                return Ok(new { data = (object)null, errorMessage = "Cannot get Bill SMS Inquiry report.", errorDetails = ex.Message });
            }
        }
    }
}
