namespace Befriender.Core.Sources.Friends.Contracts;

using System;

public interface IFriendListWindowController {
    event Action? ManualToggleTriggered;

    bool IsFriendListOpen { get; }
    bool CanManipulateFriendList();
    bool OpenFriendList();
    void CloseFriendList();
}