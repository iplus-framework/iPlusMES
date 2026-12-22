using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text;
using gip.core.datamodel;

namespace gip.mes.facility
{
    [DataContract]
#if NETFRAMEWORK
    [ACSerializeableInfo]
    [ACClassInfo(Const.PackName_VarioFacility, "en{'Facility material acceptance mode'}de{'Werksbestandteil Materialannahmemodus'}", Global.ACKinds.TACEnum)]
#endif
    public enum FacilityMaterialAcceptanceModeEnum : short
    {
        /// <summary>
        /// No check: every material is accepted on the facility
        /// </summary>
        [EnumMember]
        Off = 0,

        /// <summary>
        /// Check material assignment when picking (material must be assigned to the facility via FacilityMaterial)
        /// </summary>
        [EnumMember]
        CheckOnPicking = 1,

        /// <summary>
        /// Check material assignment on production (material must be assigned to the facility via FacilityMaterial)
        /// </summary>
        [EnumMember]
        CheckOnProduction = 2,

        /// <summary>
        /// Check material assignment on picking and production
        /// </summary>
        [EnumMember]
        CheckAll = 3,
    }
}
