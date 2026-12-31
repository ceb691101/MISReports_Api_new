using System;
using System.Collections.Generic;

namespace MISReports_Api.Models.Accounts
{
    /// <summary>
    /// One row of the "InProgressJobs (Contractors_CEB Sites) - JobWise" report.
    /// Properties map 1:1 to the columns returned by the source Oracle query.
    /// </summary>
    public class InProgressJobsFilterOptionsModel
    {
        public List<string> Contractors { get; set; } = new List<string>();
        public List<string> Districts { get; set; } = new List<string>();
    }

    public class InProgressJobsJobWiseModel
    {
        public string District { get; set; }
        public string ServiceDepoName { get; set; }
        public string Electorate { get; set; }
        public string FileNo { get; set; }
        public string ProjectNo { get; set; }
        public string FundId { get; set; }
        public string Decrp { get; set; }
        public decimal? Ht { get; set; }
        public decimal? Lt { get; set; }
        public decimal? Ss { get; set; }
        public string SupBy { get; set; }
        public decimal? CPercentage { get; set; }
        public DateTime? JobAssDate { get; set; }
        public decimal? StdCost { get; set; }
        public DateTime? TargetDate { get; set; }
        public string ConBy { get; set; }
        public string Remarks { get; set; }
        public string CodeNumber { get; set; }
        public string CctName { get; set; }
    }
}
