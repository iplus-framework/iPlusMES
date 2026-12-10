using gip.core.datamodel;

namespace gip.bso.test
{
    /// <summary>
    /// Filter for the material grid on BSOTestMRP Tab 1: which materials are listed
    /// with regard to Material.IsIntermediate. Default = WithoutIntermediates (false),
    /// All = no filter (nullable three-state).
    /// </summary>
    [ACSerializeableInfo]
    [ACClassInfo(Const.PackName_VarioDevelopment, "en{'IsIntermediateFilterEnum'}de{'IsIntermediateFilterEnum'}", Global.ACKinds.TACEnum, QRYConfig = "gip.bso.test.ACValueListIsIntermediateFilterEnum")]
    public enum IsIntermediateFilterEnum : short
    {
        /// <summary>Only materials with IsIntermediate = false (finished goods).</summary>
        WithoutIntermediates = 0,

        /// <summary>Only materials with IsIntermediate = true (semi-finished products).</summary>
        OnlyIntermediates = 1,

        /// <summary>No IsIntermediate filter — both kinds.</summary>
        All = 2,
    }

    [ACClassInfo(Const.PackName_VarioDevelopment, "en{'ACValueListIsIntermediateFilterEnum'}de{'ACValueListIsIntermediateFilterEnum'}", Global.ACKinds.TACEnumACValueList)]
    public class ACValueListIsIntermediateFilterEnum : ACValueItemList
    {
        public ACValueListIsIntermediateFilterEnum() : base("IsIntermediateFilterEnum")
        {
            AddEntry((short)IsIntermediateFilterEnum.WithoutIntermediates, "en{'Without intermediates'}de{'Ohne Zwischenprodukte'}");
            AddEntry((short)IsIntermediateFilterEnum.OnlyIntermediates, "en{'Only intermediates'}de{'Nur Zwischenprodukte'}");
            AddEntry((short)IsIntermediateFilterEnum.All, "en{'All materials'}de{'Alle Materialien'}");
        }
    }
}
