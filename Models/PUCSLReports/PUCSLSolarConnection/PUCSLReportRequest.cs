using System;
using System.Collections.Generic;

namespace MISReports_Api.Models.PUCSLReports.PUCSLSolarConnection
{
    /// <summary>
    /// Net-metering scheme type sent from the frontend SolarType selector.
    /// Maps to Informix net_type column values:
    ///   NetAccounting → net_type IN ('2','5')
    ///   NetPlus       → net_type = '3'
    ///   NetPlusPlus   → net_type = '4'
    /// </summary>
    public enum SolarNetType
    {
        NetMetering,
        NetAccounting,
        NetPlus,
        NetPlusPlus,
        All
    }

    /// <summary>
    /// Geographic scope of a PUCSL report.
    /// </summary>
    public enum PUCSLReportCategory
    {
        Province,
        Region,
        EntireCEB
    }

    /// <summary>
    /// Which PUCSL sub-report to generate.
    /// </summary>
    public enum PUCSLReportType
    {
        FixedSolarData,
        VariableSolarData,
        TotalSolarCustomers,
        RawDataForSolar,
        NetMetering,

        /// <summary>
        /// PUCSL Testing report RepIdNo 257 (Solar Connection Summary (Different)).
        /// Only handled by PUCSLTestingController; the Fixed / Variable choice
        /// is carried in PUCSLRequest.SelectedReportType.
        /// </summary>
        SolarConnectionSummaryDifferent
    }

    // ====================================================================
    //  Internal DAO request model
    //  (Built by the controller from the raw PUCSLReportRequest POST body
    //   and passed directly to FixedSolarDataDao / VariableSolarDataDao.)
    // ====================================================================

    /// <summary>
    /// Strongly-typed request object consumed by PUCSL DAOs.
    /// The controller is responsible for parsing the incoming strings
    /// (from PUCSLReportRequest) into the typed enum fields here.
    /// </summary>
    public class PUCSLRequest
    {
        /// <summary>Geographic scope: Province, Region, or EntireCEB.</summary>
        public PUCSLReportCategory ReportCategory { get; set; }

        /// <summary>
        /// prov_code when ReportCategory = Province;
        /// region code when ReportCategory = Region;
        /// null / empty for EntireCEB.
        /// </summary>
        public string TypeCode { get; set; }

        /// <summary>Bill / calculation cycle, e.g. "202501".</summary>
        public string BillCycle { get; set; }

        /// <summary>Which sub-report to run.</summary>
        public PUCSLReportType ReportType { get; set; }

        /// <summary>Net-metering scheme filter.</summary>
        public SolarNetType SolarType { get; set; }

        /// <summary>
        /// RepIdNo 257 only: the user-selected cycle, used as calc_cycle.
        /// Other reports do not send it.
        /// </summary>
        public string CalcCycle { get; set; }

        /// <summary>
        /// RepIdNo 257 only: FixedSolarData or VariableSolarData.
        /// Other reports do not send it.
        /// </summary>
        public PUCSLReportType? SelectedReportType { get; set; }
    }

    public static class SolarNetTypeHelper
    {
        public static readonly SolarNetType[] AllReportSolarTypes =
        {
            SolarNetType.NetAccounting,
            SolarNetType.NetPlus,
            SolarNetType.NetPlusPlus
        };

        public static string ToDisplayName(SolarNetType solarType)
        {
            switch (solarType)
            {
                case SolarNetType.NetMetering: return "Net Metering";
                case SolarNetType.NetAccounting: return "Net Accounting";
                case SolarNetType.NetPlus: return "Net Plus";
                case SolarNetType.NetPlusPlus: return "Net Plus Plus";
                default: return solarType.ToString();
            }
        }

        public static List<T> CollectForAllSolarTypes<T>(
            PUCSLRequest request,
            Func<PUCSLRequest, List<T>> fetchSingle,
            Action<T, string> setNetType)
        {
            var combined = new List<T>();
            foreach (var solarType in AllReportSolarTypes)
            {
                var scopedRequest = new PUCSLRequest
                {
                    ReportCategory = request.ReportCategory,
                    TypeCode = request.TypeCode,
                    BillCycle = request.BillCycle,
                    ReportType = request.ReportType,
                    SolarType = solarType
                };
                string netTypeLabel = ToDisplayName(solarType);
                var rows = fetchSingle(scopedRequest);
                foreach (var row in rows)
                {
                    setNetType(row, netTypeLabel);
                    combined.Add(row);
                }
            }
            return combined;
        }
    }
}