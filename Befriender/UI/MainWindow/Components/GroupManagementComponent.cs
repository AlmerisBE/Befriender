namespace Befriender.UI.MainWindow.Components;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.Localization.Contracts;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

public class GroupManagementComponent {
    private ICharacterGroupRepository groupRepository;
    private ICharacterRegistry registry;
    private ILocalizationService loc;

    private string newGroupBuffer = string.Empty;
    private Guid? groupToOpen = null;
    private Dictionary<Guid, string> titleBuffers = new();
    private Dictionary<Guid, string> descriptionBuffers = new();

    public string InternalName => "Tab_Groups";
    public string Name => this.loc.Translate("Tab_Groups");
    public bool IsProfilePanelOpen => false;

    public GroupManagementComponent(ICharacterGroupRepository groupRepository, ICharacterRegistry registry, ILocalizationService loc) {
        this.groupRepository = groupRepository;
        this.registry = registry;
        this.loc = loc;
    }

    public void CreateGroup(string name) {
        if (string.IsNullOrWhiteSpace(name)) return;
        this.groupRepository.AddGroup(name);
    }

    public void DeleteGroup(Guid groupId) {
        var characters = this.registry.GetAllCharacters();
        var charsInGroup = characters.Where(c => c.CustomGroupId == groupId).ToList();

        foreach (var c in charsInGroup) {
            c.CustomGroupId = null;
        }

        if (charsInGroup.Count > 0) {
            this.registry.SaveMasterList();
            this.registry.NotifyDataChanged();
        }

        this.titleBuffers.Remove(groupId);
        this.descriptionBuffers.Remove(groupId);
        this.groupRepository.RemoveGroup(groupId);
    }

    public void Draw() {
        ImGui.SetNextItemWidth(250);
        ImGui.InputTextWithHint("##newGroup", this.loc.Translate("Group_NewNameHint"), ref this.newGroupBuffer, 50);
        ImGui.SameLine();

        if (ImGuiComponents.IconButton(FontAwesomeIcon.Plus) && !string.IsNullOrWhiteSpace(this.newGroupBuffer)) {
            this.CreateGroup(this.newGroupBuffer);
            this.newGroupBuffer = string.Empty;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        var groups = this.groupRepository.GetGroups().ToList();
        var characters = this.registry.GetAllCharacters();

        if (groups.Count == 0) {
            ImGui.TextDisabled(this.loc.Translate("Group_NoGroups"));
            return;
        }

        for (int i = 0; i < groups.Count; i++) {
            var group = groups[i];
            ImGui.PushID(group.Id.ToString());

            if (this.groupToOpen == group.Id) {
                ImGui.SetNextItemOpen(true);
                this.groupToOpen = null;
            }

            if (ImGui.CollapsingHeader($"{group.Title}###Header_{group.Id}")) {
                ImGui.Spacing();

                bool canMoveUp = i > 0;
                bool canMoveDown = i < groups.Count - 1;
                float frameHeight = ImGui.GetFrameHeight();

                if (!canMoveUp) ImGui.BeginDisabled();

                if (ImGuiComponents.IconButton(FontAwesomeIcon.ArrowUp)) {
                    this.groupRepository.MoveGroupUp(group.Id);
                    this.groupToOpen = group.Id;
                }
                if (!canMoveUp) ImGui.EndDisabled();

                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.TrashAlt, this.loc.Translate("Group_Delete"))) {
                    this.DeleteGroup(group.Id);
                }

                ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - frameHeight);
                if (!canMoveDown) ImGui.BeginDisabled();

                if (ImGuiComponents.IconButton(FontAwesomeIcon.ArrowDown)) {
                    this.groupRepository.MoveGroupDown(group.Id);
                    this.groupToOpen = group.Id;
                }
                if (!canMoveDown) ImGui.EndDisabled();

                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();

                if (!this.titleBuffers.TryGetValue(group.Id, out var titleBuffer)) {
                    titleBuffer = group.Title;
                }

                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputText(this.loc.Translate("Group_Title"), ref titleBuffer, 50)) {
                    this.titleBuffers[group.Id] = titleBuffer;
                }
                if (ImGui.IsItemDeactivatedAfterEdit()) {
                    if (this.titleBuffers.Remove(group.Id, out var editedTitle)) {
                        this.groupRepository.UpdateGroup(new CharacterGroup {
                            Id = group.Id,
                            Title = editedTitle,
                            Description = group.Description
                        });
                    }
                }

                if (!this.descriptionBuffers.TryGetValue(group.Id, out var descBuffer)) {
                    descBuffer = group.Description;
                }

                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputTextMultiline(this.loc.Translate("Group_Description"), ref descBuffer, 255, new Vector2(-1, 80))) {
                    this.descriptionBuffers[group.Id] = descBuffer;
                }
                if (ImGui.IsItemDeactivatedAfterEdit()) {
                    if (this.descriptionBuffers.Remove(group.Id, out var editedDesc)) {
                        this.groupRepository.UpdateGroup(new CharacterGroup {
                            Id = group.Id,
                            Title = group.Title,
                            Description = editedDesc
                        });
                    }
                }

                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();

                var groupChars = characters.Where(c => c.CustomGroupId == group.Id && c.IsActivelyTracked).ToList();
                ImGui.Text($"{this.loc.Translate("Group_Members")} ({groupChars.Count})");

                if (ImGui.BeginListBox($"##GroupList_{group.Id}", new Vector2(-1, -1))) {
                    foreach (var c in groupChars) {
                        ImGui.Text(c.Name);
                    }
                    ImGui.EndListBox();
                }
                ImGui.Spacing();
            }
            ImGui.PopID();
        }
    }
}