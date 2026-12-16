namespace Befriender.Core.Sources.Common.Contracts;

using Befriender.Core.Characters.Models;
using System.Collections.Generic;

public interface IInfoProxyScanner {
    IEnumerable<Character> ScanEntries();
    int GetEntryCount();
    ulong GetStateHash();
    void RequestServerUpdate();
}