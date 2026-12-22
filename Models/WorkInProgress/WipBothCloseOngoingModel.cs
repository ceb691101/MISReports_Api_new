using System;

namespace MISReports_Api.Models.WorkInProgress
{
    public class WipBothCloseOngoingModel
    {
        public DateTime? PrjAssDt { get; set; }
        public string ProjectNo { get; set; }
        public string Status { get; set; }
        public string ResourceType { get; set; }
        public decimal? CommitedCost { get; set; }
        public string CctName { get; set; }
    }
}
