namespace Befriender.Core.Sources.FreeCompany.Contracts;

using Befriender.Core.Sources.Common.Contracts;

public interface IFreeCompanyScanner : IInfoProxyScanner {
    bool CanToggleNativeList();
    void ToggleNativeList();
}