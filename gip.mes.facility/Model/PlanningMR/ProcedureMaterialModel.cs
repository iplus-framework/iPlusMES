using System;

namespace gip.mes.facility
{
    /// <summary>
    /// Test-data read model: material with its current MRP procedure and usage evidence counts
    /// (mrp-playground P1, MaterialsTest tab).
    /// </summary>
    public class ProcedureMaterialModel
    {
        public Guid MaterialID { get; set; }
        public string MaterialNo { get; set; } = "";
        public string MaterialName1 { get; set; } = "";
        public short ProcedureIndex { get; set; }
        public string Unit { get; set; } = "";
        /// <summary>OutOrder positions in the last 365 days.</summary>
        public int RecentOrderCount { get; set; }
        /// <summary>FacilityBookings with this material outward in the last 365 days.</summary>
        public int RecentBookingCount { get; set; }
        /// <summary>Sum of MaterialStock.StockQuantity.</summary>
        public double StockQuantity { get; set; }
    }
}
