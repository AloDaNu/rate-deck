using MediaReviewsPortal.Infrastructure;
using MediaReviewsPortal.Models;
using MediaReviewsPortal.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediaReviewsPortal.Controllers;

[Authorize]
public class GroupsController : Controller
{
    private readonly IGroupRepository _groupRepo;

    public GroupsController(IGroupRepository groupRepo)
    {
        _groupRepo = groupRepo;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.GetUserId()!.Value;
        var vm = new GroupsIndexViewModel
        {
            MyGroups = await _groupRepo.GetUserGroupsAsync(userId)
        };
        return View(vm);
    }

    public async Task<IActionResult> Details(Guid id, Guid? folderId = null)
    {
        var userId = User.GetUserId()!.Value;
        var vm = await _groupRepo.GetGroupDetailsAsync(id, userId, folderId);
        if (vm == null) return Forbid();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateGroupDto newGroup)
    {
        if (string.IsNullOrWhiteSpace(newGroup.Name))
        {
            TempData["ToastError"] = "Укажите название группы.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.GetUserId()!.Value;
        var groupId = await _groupRepo.CreateGroupAsync(newGroup.Name, newGroup.Description, userId);
        TempData["ToastSuccess"] = $"Группа «{newGroup.Name}» создана! Приглашайте друзей по коду или логину.";
        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Join(string inviteCode)
    {
        var userId = User.GetUserId()!.Value;
        var (success, message, groupId) = await _groupRepo.JoinByInviteCodeAsync(inviteCode, userId);
        TempData[success ? "ToastSuccess" : "ToastError"] = message;
        return groupId.HasValue ? RedirectToAction(nameof(Details), new { id = groupId.Value }) : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMember(Guid groupId, string username)
    {
        var userId = User.GetUserId()!.Value;
        var (success, message) = await _groupRepo.AddMemberByUsernameAsync(groupId, username, userId);
        TempData[success ? "ToastSuccess" : "ToastError"] = message;
        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(Guid groupId, Guid targetUserId)
    {
        var userId = User.GetUserId()!.Value;
        var ok = await _groupRepo.RemoveMemberAsync(groupId, targetUserId, userId);
        TempData[ok ? "ToastInfo" : "ToastError"] = ok ? "Участник удалён из группы." : "Недостаточно прав.";
        return targetUserId == userId && ok ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateGroup(Guid groupId, string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["ToastError"] = "Название группы не может быть пустым.";
            return RedirectToAction(nameof(Details), new { id = groupId });
        }

        var userId = User.GetUserId()!.Value;
        var ok = await _groupRepo.UpdateGroupAsync(groupId, name, description ?? "", userId);
        TempData[ok ? "ToastSuccess" : "ToastError"] = ok ? "Данные группы обновлены." : "Редактировать группу может только владелец.";
        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteGroup(Guid groupId)
    {
        var userId = User.GetUserId()!.Value;
        var ok = await _groupRepo.DeleteGroupAsync(groupId, userId);
        TempData[ok ? "ToastInfo" : "ToastError"] = ok ? "Группа удалена." : "Удалить группу может только владелец.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateFolder(Guid groupId, string name, string? description, string? icon, string? color)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["ToastError"] = "Введите название папки.";
            return RedirectToAction(nameof(Details), new { id = groupId });
        }

        var userId = User.GetUserId()!.Value;
        var folderId = await _groupRepo.CreateFolderAsync(groupId, name, description ?? "", icon ?? "DIR", color ?? "#e8a838", userId);
        TempData[folderId.HasValue ? "ToastSuccess" : "ToastError"] = folderId.HasValue ? $"Папка «{name}» создана!" : "Ошибка создания папки.";
        return RedirectToAction(nameof(Details), new { id = groupId, folderId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFolder(Guid groupId, Guid folderId)
    {
        var userId = User.GetUserId()!.Value;
        await _groupRepo.DeleteFolderAsync(folderId, groupId, userId);
        TempData["ToastInfo"] = "Папка удалена.";
        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToFolder(Guid folderId, Guid mediaItemId, Guid? groupId, string? note, string? returnUrl)
    {
        var userId = User.GetUserId()!.Value;
        var ok = await _groupRepo.AddItemToFolderAsync(folderId, mediaItemId, userId, note);
        TempData[ok ? "ToastSuccess" : "ToastError"] = ok ? "Тайтл добавлен в папку!" : "Не удалось добавить в папку.";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        if (groupId.HasValue)
            return RedirectToAction(nameof(Details), new { id = groupId.Value, folderId });

        return RedirectToAction("Details", "Media", new { id = mediaItemId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveFromFolder(Guid groupId, Guid folderId, Guid mediaItemId)
    {
        var userId = User.GetUserId()!.Value;
        await _groupRepo.RemoveItemFromFolderAsync(folderId, mediaItemId, userId);
        TempData["ToastInfo"] = "Тайтл убран из папки.";
        return RedirectToAction(nameof(Details), new { id = groupId, folderId });
    }
}
