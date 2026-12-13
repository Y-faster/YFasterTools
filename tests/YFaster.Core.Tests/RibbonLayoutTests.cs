using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YFaster.Core;

namespace YFaster.Core.Tests
{
    public class RibbonLayoutTests
    {
        private static CommandDescriptor Cmd(string name, Discipline d, int order = 100, bool requiresC3D = false)
        {
            var a = new RibbonCommandAttribute(d, name) { Order = order };
            if (requiresC3D) a.RequiresCivil3D = true;
            return new CommandDescriptor(name, a);
        }

        [Fact]
        public void Macro_UsesUnderscoreDotPrefix() =>
            Assert.Equal("_.YT_X ", new CommandDescriptor("YT_X", new RibbonCommandAttribute(Discipline.HeThong, "X")).Macro);

        [Fact]
        public void Build_NullCommands_Throws() =>
            Assert.Throws<ArgumentNullException>(() => RibbonLayout.Build(null!, true));

        [Fact]
        public void PureAutoCad_OnlyCadTab()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_C3D_TUYEN", Discipline.GiaoThong),
                Cmd("YT_TONGDAI", Discipline.ThongKe),
                Cmd("YT_ABOUT", Discipline.HeThong),
            }, civil3DLoaded: false);

            var tab = Assert.Single(tabs);
            Assert.Equal(RibbonTabKind.Cad, tab.Tab);
            Assert.DoesNotContain(tab.Panels.SelectMany(p => p.Commands), c => c.GlobalName == "YT_C3D_TUYEN");
        }

        [Fact]
        public void Civil3D_HasCivil3DTabBeforeCad()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_TONGDAI", Discipline.ThongKe),
                Cmd("YT_C3D_TUYEN", Discipline.GiaoThong),
            }, civil3DLoaded: true);

            Assert.Equal(new[] { RibbonTabKind.Civil3D, RibbonTabKind.Cad }, tabs.Select(t => t.Tab).ToArray());
        }

        [Fact]
        public void TabTitlesAndIds()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_TONGDAI", Discipline.ThongKe),
                Cmd("YT_C3D_TUYEN", Discipline.GiaoThong),
            }, true);
            Assert.Equal("YT Civil 3D", tabs[0].Title);
            Assert.Equal("YT_TAB_C3D", tabs[0].Id);
            Assert.Equal("YT CAD", tabs[1].Title);
            Assert.Equal("YT_TAB_CAD", tabs[1].Id);
            Assert.Equal("YT Civil 3D", DisciplineInfo.TabTitle(RibbonTabKind.Civil3D));
            Assert.Equal("YT CAD", DisciplineInfo.TabTitle(RibbonTabKind.Cad));
            Assert.Equal("YT_TAB_C3D", DisciplineInfo.TabId(RibbonTabKind.Civil3D));
            Assert.Equal("YT_TAB_CAD", DisciplineInfo.TabId(RibbonTabKind.Cad));
        }

        [Fact]
        public void EmptyPanels_AreHidden()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_C3D_TUYEN", Discipline.GiaoThong),
                Cmd("YT_ABOUT", Discipline.HeThong),
            }, true);

            Assert.Equal(new[] { Discipline.GiaoThong }, tabs[0].Panels.Select(p => p.Info.Discipline).ToArray());
            Assert.Equal(new[] { Discipline.HeThong }, tabs[1].Panels.Select(p => p.Info.Discipline).ToArray());
            Assert.All(tabs.SelectMany(t => t.Panels), p => Assert.NotEmpty(p.Commands));
        }

        [Fact]
        public void TabWithoutPanels_IsHidden()
        {
            // Civil 3D đã nạp nhưng không có lệnh nào ở tab Civil 3D -> chỉ còn tab CAD.
            var tabs = RibbonLayout.Build(new[] { Cmd("YT_ABOUT", Discipline.HeThong) }, true);
            Assert.Equal(RibbonTabKind.Cad, Assert.Single(tabs).Tab);

            // Chỉ có lệnh tab Civil 3D -> chỉ còn tab Civil 3D.
            tabs = RibbonLayout.Build(new[] { Cmd("YT_C3D_TUYEN", Discipline.GiaoThong) }, true);
            Assert.Equal(RibbonTabKind.Civil3D, Assert.Single(tabs).Tab);

            Assert.Empty(RibbonLayout.Build(Array.Empty<CommandDescriptor>(), true));
            Assert.Empty(RibbonLayout.Build(new[] { Cmd("YT_C3D_TUYEN", Discipline.GiaoThong) }, false));
        }

        [Fact]
        public void DuplicateNames_TakeOne()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_ABOUT", Discipline.HeThong),
                Cmd("YT_ABOUT", Discipline.HeThong),
                Cmd("yt_about", Discipline.HeThong),
            }, false);
            Assert.Single(Assert.Single(Assert.Single(tabs).Panels).Commands);
        }

        [Fact]
        public void PanelCommands_SortedByOrderThenName()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_C", Discipline.HeThong, order: 10),
                Cmd("YT_B", Discipline.HeThong, order: 5),
                Cmd("YT_A", Discipline.HeThong, order: 10),
                Cmd("YT_D", Discipline.HeThong, order: 1),
            }, false);
            var names = tabs.Single().Panels.Single().Commands.Select(c => c.GlobalName).ToArray();
            Assert.Equal(new[] { "YT_D", "YT_B", "YT_A", "YT_C" }, names);
        }

        [Fact]
        public void Panels_FollowDisciplineInfoOrder()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_X1", Discipline.HeThong),
                Cmd("YT_X2", Discipline.ThongKe),
                Cmd("YT_X3", Discipline.CapNuoc),
                Cmd("YT_X4", Discipline.KhaoSat),
            }, true);
            Assert.Equal(new[] { Discipline.KhaoSat, Discipline.CapNuoc }, tabs[0].Panels.Select(p => p.Info.Discipline).ToArray());
            Assert.Equal(new[] { Discipline.ThongKe, Discipline.HeThong }, tabs[1].Panels.Select(p => p.Info.Discipline).ToArray());
        }

        [Fact]
        public void CadCommandRequiringCivil3D_HiddenWithoutCivil3D()
        {
            var cmds = new[]
            {
                Cmd("YT_TONGDAI", Discipline.ThongKe),
                Cmd("YT_TK_C3D", Discipline.ThongKe, requiresC3D: true),
            };
            var noC3D = RibbonLayout.Build(cmds, false);
            Assert.Equal(new[] { "YT_TONGDAI" },
                noC3D.Single().Panels.Single().Commands.Select(c => c.GlobalName).ToArray());

            var withC3D = RibbonLayout.Build(cmds, true);
            Assert.Equal(2, withC3D.Single(t => t.Tab == RibbonTabKind.Cad).Panels.Single().Commands.Count);
        }

        [Fact]
        public void CadPanelHidden_WhenAllItsCommandsRequireCivil3D()
        {
            var tabs = RibbonLayout.Build(new[]
            {
                Cmd("YT_ABOUT", Discipline.HeThong),
                Cmd("YT_TK_C3D", Discipline.ThongKe, requiresC3D: true),
            }, false);
            Assert.Equal(new[] { Discipline.HeThong }, tabs.Single().Panels.Select(p => p.Info.Discipline).ToArray());
        }
    }

    public class DisciplineInfoTests
    {
        [Fact]
        public void All_Civil3DPanelsFirst()
        {
            var tabs = DisciplineInfo.All.Select(i => i.Tab).ToList();
            int firstCad = tabs.IndexOf(RibbonTabKind.Cad);
            Assert.True(firstCad > 0);
            Assert.All(tabs.Take(firstCad), t => Assert.Equal(RibbonTabKind.Civil3D, t));
            Assert.All(tabs.Skip(firstCad), t => Assert.Equal(RibbonTabKind.Cad, t));
        }

        [Fact]
        public void EveryDisciplineValue_HasInfo()
        {
            foreach (Discipline d in Enum.GetValues(typeof(Discipline)))
            {
                var info = DisciplineInfo.Get(d);
                Assert.Equal(d, info.Discipline);
                Assert.Single(DisciplineInfo.All, i => i.Discipline == d);
            }
            Assert.Equal(Enum.GetValues(typeof(Discipline)).Length, DisciplineInfo.All.Count);
        }

        [Fact]
        public void Info_HasTitleAndColor()
        {
            Assert.All(DisciplineInfo.All, i =>
            {
                Assert.False(string.IsNullOrWhiteSpace(i.Title));
                Assert.Matches("^#[0-9A-Fa-f]{6}$", i.ColorHex);
                if (i.Tab == RibbonTabKind.Civil3D) Assert.False(string.IsNullOrEmpty(i.Code));
            });
        }

        [Fact]
        public void Get_UnknownValue_Throws() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => DisciplineInfo.Get((Discipline)999));
    }

    public class RibbonCommandAttributeTests
    {
        [Fact]
        public void RequiresCivil3D_TrueForCivil3DPanels()
        {
            foreach (var info in DisciplineInfo.All)
            {
                var a = new RibbonCommandAttribute(info.Discipline, "X");
                Assert.Equal(info.Tab == RibbonTabKind.Civil3D, a.RequiresCivil3D);
            }
        }

        [Fact]
        public void RequiresCivil3D_CannotBeTurnedOffForCivil3DPanel()
        {
            var a = new RibbonCommandAttribute(Discipline.GiaoThong, "X") { RequiresCivil3D = false };
            Assert.True(a.RequiresCivil3D);
        }

        [Fact]
        public void RequiresCivil3D_CanBeSetForCadPanel()
        {
            var a = new RibbonCommandAttribute(Discipline.ThongKe, "X") { RequiresCivil3D = true };
            Assert.True(a.RequiresCivil3D);
        }

        [Fact]
        public void Defaults()
        {
            var a = new RibbonCommandAttribute(Discipline.HeThong, "X");
            Assert.Equal(Services.CommandAccess.ReadOnly, a.Access);
            Assert.Null(a.Service);
            Assert.Equal(100, a.Order);
            Assert.True(a.Large);
        }

        [Fact]
        public void EffectiveDescription_PrefersDescription()
        {
            var a = new RibbonCommandAttribute(Discipline.HeThong, "Danh\nmục") { Tooltip = "Gợi ý", Description = "Mô tả" };
            Assert.Equal("Mô tả", a.EffectiveDescription);
        }

        [Fact]
        public void EffectiveDescription_FallsBackToTooltip()
        {
            var a = new RibbonCommandAttribute(Discipline.HeThong, "Danh\nmục") { Tooltip = "Gợi ý" };
            Assert.Equal("Gợi ý", a.EffectiveDescription);
        }

        [Fact]
        public void EffectiveDescription_FallsBackToLabel_NewlineReplaced()
        {
            var a = new RibbonCommandAttribute(Discipline.HeThong, "Danh sách\ntuyến");
            Assert.Equal("Danh sách tuyến", a.EffectiveDescription);
        }
    }
}
