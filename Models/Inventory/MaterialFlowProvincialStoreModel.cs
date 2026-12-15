using System;

namespace MISReports_Api.Models.Inventory
{
    public class MaterialFlowProvincialStoreModel
    {
        // C8 - destination cost centre id (intrhmt.des_dept_id)
        public string DesDeptId { get; set; }
        // MAT_CD
        public string MatCd { get; set; }
        // MAT_NM
        public string MatNm { get; set; }
        // COMMITED_COST - SUM(+/- trx_qty); a quantity, despite the alias
        public decimal? CommitedCost { get; set; }
        // CCT_NAME - name of the selected cost centre
        public string CctName { get; set; }
        // DES_CCT_NAME - name of the destination cost centre
        public string DesCctName { get; set; }
        // AREA - company name of the destination cost centre
        public string Area { get; set; }
    }
}
