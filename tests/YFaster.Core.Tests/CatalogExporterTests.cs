using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YFaster.Core;
using YFaster.Core.Catalog;
using YFaster.Core.GiaoThong;
using YFaster.Core.Json;
using YFaster.Core.Services;

namespace YFaster.Core.Tests
{
    /// <summary>Dịch vụ giả để kiểm tra danh mục (không cần Civil 3D).</summary>
    public sealed class FakeAlignmentListService : CommandService<AlignmentListInput, AlignmentListResult>
    {
        public override string CommandName => "YT_C3D_TUYEN";
        public override CommandAccess Access => CommandAccess.ReadOnly;
        protected override AlignmentListResult Execute(AlignmentListInput input, ServiceContext context) =>
            new AlignmentListResult();
    }

    public class CatalogExporterTests
    {
        private static CommandDescriptor Cmd(string name, Discipline d, string label, int order = 100,
            Type? service = null, string? description = null, string? tooltip = null,
            CommandAccess access = CommandAccess.ReadOnly, bool requiresC3D = false)
        {
            var a = new RibbonCommandAttribute(d, label)
            {
                Order = order, Service = service, Description = description, Tooltip = tooltip, Access = access,
            };
            if (requiresC3D) a.RequiresCivil3D = true;
            return new CommandDescriptor(name, a);
        }

        private static IReadOnlyList<CommandDescriptor> Sample() => new[]
        {
            Cmd("YT_ABOUT", Discipline.HeThong, "Giới thiệu", order: 10, tooltip: "Thông tin phiên bản"),
            Cmd("YT_TONGDAI", Discipline.ThongKe, "Tổng\nchiều dài", description: "Tổng chiều dài theo lớp.", access: CommandAccess.ReadOnly),
            Cmd("YT_C3D_TUYEN", Discipline.GiaoThong, "Danh sách\ntuyến", service: typeof(FakeAlignmentListService),
                description: "Liệt kê mọi Alignment."),
            Cmd("YT_DANHMUC", Discipline.HeThong, "Danh mục\nlệnh", order: 5),
            Cmd("YT_RIBBON", Discipline.HeThong, "Ribbon", order: 10),
        };

        private static JsonValue Find(JsonValue root, string name) =>
            root["commands"]!.Items.Single(c => c["name"]!.AsString() == name);

        [Fact]
        public void Root_Fields()
        {
            var root = CatalogExporter.Build(Sample());
            Assert.Equal(JsonKind.String, root["schemaVersion"]!.Kind);
            Assert.Equal("1", root["schemaVersion"]!.AsString());
            Assert.Equal("YFaster Tools", root["product"]!.AsString());
            Assert.Equal(JsonKind.Array, root["commands"]!.Kind);
            Assert.Equal(5, root["commands"]!.Items.Count);
        }

        [Fact]
        public void HeadlessCommand_Fields()
        {
            var c = Find(CatalogExporter.Build(Sample()), "YT_C3D_TUYEN");
            Assert.Equal("Danh sách tuyến", c["label"]!.AsString());
            Assert.Equal("Liệt kê mọi Alignment.", c["description"]!.AsString());
            Assert.Equal("Civil3D", c["tab"]!.AsString());
            Assert.Equal("GiaoThong", c["panel"]!.AsString());
            Assert.Equal("Giao thông", c["panelTitle"]!.AsString());
            Assert.Equal("ReadOnly", c["access"]!.AsString());
            Assert.True(c["requiresCivil3D"]!.AsBool());
            Assert.True(c["headless"]!.AsBool());
            Assert.Equal(JsonKind.Object, c["inputSchema"]!.Kind);
            Assert.Equal(JsonKind.Object, c["resultSchema"]!.Kind);
            Assert.Equal("AlignmentListInput", c["inputSchema"]!["title"]!.AsString());
            Assert.Equal("AlignmentListResult", c["resultSchema"]!["title"]!.AsString());
            Assert.NotNull(c["inputSchema"]!["properties"]!["nameContains"]);
        }

        [Fact]
        public void HeadlessSchemas_EqualGenerator()
        {
            var c = Find(CatalogExporter.Build(Sample()), "YT_C3D_TUYEN");
            Assert.Equal(JsonSchemaGenerator.Generate(typeof(AlignmentListInput)).ToJson(), c["inputSchema"]!.ToJson());
            Assert.Equal(JsonSchemaGenerator.Generate(typeof(AlignmentListResult)).ToJson(), c["resultSchema"]!.ToJson());
        }

        [Fact]
        public void NonHeadlessCommand_Fields()
        {
            var c = Find(CatalogExporter.Build(Sample()), "YT_TONGDAI");
            Assert.Equal("Tổng chiều dài", c["label"]!.AsString());
            Assert.Equal("Tổng chiều dài theo lớp.", c["description"]!.AsString());
            Assert.Equal("Cad", c["tab"]!.AsString());
            Assert.Equal("ThongKe", c["panel"]!.AsString());
            Assert.Equal("Thống kê", c["panelTitle"]!.AsString());
            Assert.Equal("ReadOnly", c["access"]!.AsString());
            Assert.False(c["requiresCivil3D"]!.AsBool());
            Assert.False(c["headless"]!.AsBool());
            Assert.Null(c["inputSchema"]);
            Assert.Null(c["resultSchema"]);
        }

        [Fact]
        public void Description_UsesEffectiveDescription()
        {
            var root = CatalogExporter.Build(Sample());
            Assert.Equal("Thông tin phiên bản", Find(root, "YT_ABOUT")["description"]!.AsString());
            Assert.Equal("Danh mục lệnh", Find(root, "YT_DANHMUC")["description"]!.AsString());
        }

        [Fact]
        public void WriteAccess_AndCadRequiresCivil3D()
        {
            var root = CatalogExporter.Build(new[]
            {
                Cmd("YT_GHI", Discipline.BangBieu, "Ghi", access: CommandAccess.Write, requiresC3D: true),
            });
            var c = Find(root, "YT_GHI");
            Assert.Equal("Write", c["access"]!.AsString());
            Assert.True(c["requiresCivil3D"]!.AsBool());
            Assert.Equal("Cad", c["tab"]!.AsString());
        }

        [Fact]
        public void ServiceNotCommandService_IsNotHeadless()
        {
            var c = Find(CatalogExporter.Build(new[]
            {
                Cmd("YT_SAI", Discipline.HeThong, "Sai", service: typeof(string)),
            }), "YT_SAI");
            Assert.False(c["headless"]!.AsBool());
            Assert.Null(c["inputSchema"]);
            Assert.Null(c["resultSchema"]);
        }

        [Fact]
        public void Order_TabThenPanelThenOrderThenName()
        {
            var root = CatalogExporter.Build(new[]
            {
                Cmd("YT_Z", Discipline.HeThong, "Z", order: 1),
                Cmd("YT_TK", Discipline.ThongKe, "TK", order: 500),
                Cmd("YT_CN", Discipline.CapNuoc, "CN"),
                Cmd("YT_B", Discipline.HeThong, "B", order: 50),
                Cmd("YT_A", Discipline.HeThong, "A", order: 50),
                Cmd("YT_KS", Discipline.KhaoSat, "KS", order: 999),
                Cmd("YT_GT", Discipline.GiaoThong, "GT"),
            });
            var names = root["commands"]!.Items.Select(c => c["name"]!.AsString()).ToArray();
            Assert.Equal(new[] { "YT_KS", "YT_GT", "YT_CN", "YT_TK", "YT_Z", "YT_A", "YT_B" }, names);
        }

        [Fact]
        public void IncludesCivil3DCommands_Always()
        {
            // Danh mục không phụ thuộc Civil 3D đã nạp hay chưa: lệnh Civil 3D vẫn có, kèm requiresCivil3D.
            var names = CatalogExporter.Build(Sample())["commands"]!.Items.Select(c => c["name"]!.AsString()).ToList();
            Assert.Contains("YT_C3D_TUYEN", names);
            Assert.Equal("YT_C3D_TUYEN", names[0]);
        }

        [Fact]
        public void DuplicateNames_TakeOne()
        {
            var root = CatalogExporter.Build(new[]
            {
                Cmd("YT_ABOUT", Discipline.HeThong, "Giới thiệu"),
                Cmd("YT_ABOUT", Discipline.HeThong, "Giới thiệu"),
            });
            Assert.Single(root["commands"]!.Items);
        }

        [Fact]
        public void Empty_HasEmptyCommands()
        {
            var root = CatalogExporter.Build(Array.Empty<CommandDescriptor>());
            Assert.Empty(root["commands"]!.Items);
            Assert.Equal("YFaster Tools", root["product"]!.AsString());
        }

        [Fact]
        public void ToJson_ParsesBack()
        {
            string json = CatalogExporter.ToJson(Sample());
            Assert.Contains("\n", json);
            var root = JsonValue.Parse(json);
            Assert.Equal(CatalogExporter.Build(Sample()).ToJson(), root.ToJson());
            Assert.Contains("Danh sách tuyến", json);

            string compact = CatalogExporter.ToJson(Sample(), indented: false);
            Assert.DoesNotContain("\n", compact);
            Assert.Equal(root.ToJson(), JsonValue.Parse(compact).ToJson());
        }
    }
}
