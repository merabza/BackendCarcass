using System;
using System.Linq;
using System.Threading.Tasks;
using BackendCarcass.Application.Repositories;
using BackendCarcass.Application.Repositories.Models;
using BackendCarcass.Application.Tests.TestInfrastructure;
using BackendCarcass.Domain.DataTypes;
using BackendCarcass.Domain.ManyToManyJoins;
using BackendCarcass.Domain.MenuGroups;
using BackendCarcass.Domain.MenuItems;
using BackendCarcass.Domain.QueryModels;
using BackendCarcass.Domain.Roles;
using BackendCarcass.Domain.Users;
using Moq;
using SystemTools.SystemToolsShared;
using Xunit;

namespace BackendCarcass.Application.Tests.Repositories;

// The main menu lists an item once, also for a user whose several roles grant it or its group
public sealed class MenuRightsRepositoryTests : IDisposable
{
    private const string UserName = "TESTER";
    private const int UsersDtId = 1;
    private const int RolesDtId = 2;
    private const int MenuDtId = 3;
    private const int MenuGroupsDtId = 4;

    private readonly CarcassSqliteDatabase _db = new();
    private readonly MenuRightsRepository _sut;

    public MenuRightsRepositoryTests()
    {
        _db.Context.DataTypes.AddRange(NewDataType(UsersDtId, "Users"), NewDataType(RolesDtId, "Roles"),
            NewDataType(MenuDtId, "Menu"), NewDataType(MenuGroupsDtId, "MenuGroups"));
        _db.Context.MenuGroups.AddRange(new MenuGroup { MengId = 1, MengKey = "Late", MengName = "Late", SortId = 2 },
            new MenuGroup { MengId = 2, MengKey = "Early", MengName = "Early", SortId = 1 });
        _db.Context.Menu.AddRange(NewItem(1, "second", 1, 2), NewItem(2, "first", 1, 1), NewItem(3, "only", 2, 0));
        _db.Context.SaveChanges();
        _sut = new MenuRightsRepository(_db.Context,
            Mock.Of<IDatabaseAbstraction>(d =>
                d.GetTableName<User>() == "Users" && d.GetTableName<Role>() == "Roles" &&
                d.GetTableName<MenuItem>() == "Menu" && d.GetTableName<MenuGroup>() == "MenuGroups"));
    }

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public async Task MainMenu_lists_every_granted_item_once_in_order_when_two_roles_grant_it()
    {
        Grant(UsersDtId, UserName, RolesDtId, "Admin", "Accountant");
        foreach (string role in new[] { "Admin", "Accountant" })
        {
            Grant(RolesDtId, role, MenuGroupsDtId, "Late", "Early");
            Grant(RolesDtId, role, MenuDtId, "second", "first", "only");
        }

        MainMenuModel menu = await _sut.MainMenu(UserName);

        Assert.Equal(["Early: only", "Late: first, second"], Describe(menu));
    }

    [Fact]
    public async Task MainMenu_combines_the_groups_and_items_of_the_roles()
    {
        Grant(UsersDtId, UserName, RolesDtId, "Admin", "Accountant");
        Grant(RolesDtId, "Admin", MenuGroupsDtId, "Late");
        Grant(RolesDtId, "Accountant", MenuGroupsDtId, "Late");
        Grant(RolesDtId, "Admin", MenuDtId, "first");
        Grant(RolesDtId, "Accountant", MenuDtId, "second", "only");

        MainMenuModel menu = await _sut.MainMenu(UserName);

        Assert.Equal(["Late: first, second"], Describe(menu));
    }

    [Fact]
    public async Task MainMenu_is_empty_when_only_another_user_has_the_role()
    {
        Grant(UsersDtId, "OTHER", RolesDtId, "Admin");
        Grant(RolesDtId, "Admin", MenuGroupsDtId, "Late");
        Grant(RolesDtId, "Admin", MenuDtId, "first");

        MainMenuModel menu = await _sut.MainMenu(UserName);

        Assert.Empty(menu.MenuGroups);
    }

    private static string[] Describe(MainMenuModel menu)
    {
        return
        [
            .. menu.MenuGroups.Select((MenuGroupModel g) =>
                $"{g.MengKey}: {string.Join(", ", g.Menu.Select(m => m.MenKey))}")
        ];
    }

    private void Grant(int parentTypeId, string parentKey, int childTypeId, params string[] childKeys)
    {
        _db.Context.ManyToManyJoins.AddRange(childKeys.Select(childKey =>
            new ManyToManyJoin { PtId = parentTypeId, PKey = parentKey, CtId = childTypeId, CKey = childKey }));
        _db.Context.SaveChanges();
    }

    private static DataType NewDataType(int id, string table)
    {
        return new DataType
        {
            DtId = id, DtName = table, DtNameNominative = table, DtNameGenitive = table, DtTable = table
        };
    }

    private static MenuItem NewItem(int id, string key, int groupId, int sortId)
    {
        return new MenuItem
        {
            MenId = id, MenKey = key, MenName = key, MenLinkKey = key, MenGroupId = groupId, SortId = sortId
        };
    }
}
