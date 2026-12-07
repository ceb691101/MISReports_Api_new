using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class CCSupplierMasterDAL
    {
        private readonly string _connectionString;

        public CCSupplierMasterDAL()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["HQOracle"];
            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                throw new ConfigurationErrorsException("The 'HQOracle' connection string is missing or empty in Web.config.");
            _connectionString = settings.ConnectionString;
        }

        private static string GetString(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i)).Trim();
        }

        public List<CCSupplierMasterModel> GetCCSupplierMaster(string costCtr)
        {
            if (string.IsNullOrWhiteSpace(costCtr))
                throw new ArgumentException("Cost center is required.", nameof(costCtr));

            const string query = @"
SELECT DISTINCT
       T1.SUP_CD, T1.SUP_NM, T1.SUP_CAT, T1.SUB_AC, T1.EXP_CD, T1.CONT_NO, T1.CONT_PRSN,
       T1.ADDRS_1, T1.ADDRS_2, T1.ADDRS_3, T1.ADDRS_4, T1.FAX_NO,
       (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name
FROM   CBSUPM T1
WHERE  :costctr = T1.DEPT_ID
ORDER BY 1 ASC";

            var result = new List<CCSupplierMasterModel>();

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costCtr.Trim();

                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        result.Add(new CCSupplierMasterModel
                        {
                            SupCd = GetString(r, "SUP_CD"),
                            SupNm = GetString(r, "SUP_NM"),
                            SupCat = GetString(r, "SUP_CAT"),
                            SubAc = GetString(r, "SUB_AC"),
                            ExpCd = GetString(r, "EXP_CD"),
                            ContNo = GetString(r, "CONT_NO"),
                            ContPrsn = GetString(r, "CONT_PRSN"),
                            Addrs1 = GetString(r, "ADDRS_1"),
                            Addrs2 = GetString(r, "ADDRS_2"),
                            Addrs3 = GetString(r, "ADDRS_3"),
                            Addrs4 = GetString(r, "ADDRS_4"),
                            FaxNo = GetString(r, "FAX_NO"),
                            CctName = GetString(r, "CCT_NAME")
                        });
                    }
                }
            }

            return result;
        }
    }
}
