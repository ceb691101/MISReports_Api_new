namespace MISReports_Api.Models
{
    /// <summary>One account line of the "Annual Budget (OPEX)" report.</summary>
    public class AnnualBudgetOpexModel
    {
        public string CatFlag { get; set; }      // X = expenditure, I = income
        public string TitleCd { get; set; }
        public string CatCode { get; set; }      // category (title) name used as the group heading
        public string Account { get; set; }
        public string CatName { get; set; }      // account description
        public decimal? ActualPrv { get; set; }  // previous year actual (at the selected month)
        public decimal? Actual { get; set; }     // current year actual Jan - July
        public decimal? TotalBudget { get; set; }// approved budget of the current year
        public string CctName { get; set; }
    }
}
