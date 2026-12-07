using gip.mes.datamodel;
using System;

namespace gip.mes.facility
{
    /// <summary>
    /// Basic item for calculation of planning material requirements.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    public class PlanningMRItem<T>
    {

        public DateTime ConsumptionDate { get;set; }

        public Material Material { get; set; }  

        public T Item { get; set; }

        /// <summary>Workflow (02.02): true when the material is already selected in the planning.</summary>
        public bool Selected { get; set; }

        /// <summary>Workflow (02.02): open OutOrder root positions for this material, any date.</summary>
        public int OpenPosCount { get; set; }

        /// <summary>Workflow (02.02): open OutOrder root positions with delivery date in the planning period.</summary>
        public int OpenPosInPeriodCount { get; set; }


        public override string ToString()
        {
            return $"[{ConsumptionDate}] | {Material.MaterialNo} | {Item}";
        }
    }
}
