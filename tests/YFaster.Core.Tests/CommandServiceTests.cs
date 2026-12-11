using System;
using System.Linq;
using Xunit;
using YFaster.Core.Services;

namespace YFaster.Core.Tests
{
    public sealed class EchoInput
    {
        public string Text { get; set; } = "mặc định";
    }

    public sealed class EchoResult
    {
        public string Text { get; set; } = string.Empty;
        public bool DryRun { get; set; }
    }

    public class EchoService : CommandService<EchoInput, EchoResult>
    {
        public override string CommandName => "YT_ECHO";
        public override CommandAccess Access => CommandAccess.ReadOnly;
        public EchoInput? LastInput { get; private set; }

        protected override EchoResult Execute(EchoInput input, ServiceContext context)
        {
            LastInput = input;
            context.Info("Đã chạy");
            return new EchoResult { Text = input.Text, DryRun = context.DryRun };
        }
    }

    /// <summary>Con gián tiếp: kế thừa qua một lớp trung gian.</summary>
    public sealed class DerivedEchoService : EchoService { }

    public sealed class NotAService { }

    public class CommandServiceTests
    {
        [Fact]
        public void TryGetIoTypes_DirectSubclass()
        {
            Assert.True(CommandService<EchoInput, EchoResult>.TryGetIoTypes(typeof(EchoService), out var i, out var r));
            Assert.Equal(typeof(EchoInput), i);
            Assert.Equal(typeof(EchoResult), r);
        }

        [Fact]
        public void TryGetIoTypes_IndirectSubclass()
        {
            Assert.True(CommandService<EchoInput, EchoResult>.TryGetIoTypes(typeof(DerivedEchoService), out var i, out var r));
            Assert.Equal(typeof(EchoInput), i);
            Assert.Equal(typeof(EchoResult), r);
        }

        [Fact]
        public void TryGetIoTypes_WorksFromAnyClosedGeneric()
        {
            // Phương thức tĩnh trên lớp generic: gọi từ bản đóng khác vẫn phải nhận ra dịch vụ.
            Assert.True(CommandService<YFaster.Core.GiaoThong.AlignmentListInput, YFaster.Core.GiaoThong.AlignmentListResult>
                .TryGetIoTypes(typeof(EchoService), out var i, out _));
            Assert.Equal(typeof(EchoInput), i);
        }

        [Theory]
        [InlineData(typeof(NotAService))]
        [InlineData(typeof(string))]
        [InlineData(typeof(object))]
        public void TryGetIoTypes_NotAService_False(Type t) =>
            Assert.False(CommandService<EchoInput, EchoResult>.TryGetIoTypes(t, out _, out _));

        [Fact]
        public void Interface_ExposesTypesAndName()
        {
            ICommandService s = new EchoService();
            Assert.Equal("YT_ECHO", s.CommandName);
            Assert.Equal(CommandAccess.ReadOnly, s.Access);
            Assert.Equal(typeof(EchoInput), s.InputType);
            Assert.Equal(typeof(EchoResult), s.ResultType);
        }

        [Fact]
        public void Run_NullInput_CreatesNewInput()
        {
            var s = new EchoService();
            var r = s.Run(null!, new ServiceContext());
            Assert.NotNull(s.LastInput);
            Assert.Equal("mặc định", r.Text);
        }

        [Fact]
        public void InterfaceRun_NullInput_CreatesNewInput()
        {
            ICommandService s = new EchoService();
            var r = Assert.IsType<EchoResult>(s.Run(null!, new ServiceContext()));
            Assert.Equal("mặc định", r.Text);
        }

        [Fact]
        public void InterfaceRun_PassesInput()
        {
            ICommandService s = new EchoService();
            var r = Assert.IsType<EchoResult>(s.Run(new EchoInput { Text = "abc" }, new ServiceContext()));
            Assert.Equal("abc", r.Text);
        }

        [Fact]
        public void InterfaceRun_WrongInputType_ArgumentException()
        {
            ICommandService s = new EchoService();
            Assert.Throws<ArgumentException>(() => s.Run("sai kiểu", new ServiceContext()));
        }

        [Fact]
        public void Run_NullContext_ArgumentNullException()
        {
            var s = new EchoService();
            Assert.Throws<ArgumentNullException>(() => s.Run(new EchoInput(), null!));
            Assert.Throws<ArgumentNullException>(() => ((ICommandService)s).Run(new EchoInput(), null!));
        }

        [Fact]
        public void Context_DryRun()
        {
            Assert.False(new ServiceContext().DryRun);
            Assert.True(new ServiceContext(dryRun: true).DryRun);
            Assert.True(new EchoService().Run(new EchoInput(), new ServiceContext(true)).DryRun);
        }

        [Fact]
        public void Context_InfoWarn_RecordMessages()
        {
            var ctx = new ServiceContext();
            ctx.Info("Thông tin");
            ctx.Warn("Chú ý");
            Assert.Equal(2, ctx.Messages.Count);
            Assert.Equal(ServiceMessageLevel.Info, ctx.Messages[0].Level);
            Assert.Equal("Thông tin", ctx.Messages[0].Text);
            Assert.Equal(ServiceMessageLevel.Warning, ctx.Messages[1].Level);
            Assert.Equal("Chú ý", ctx.Messages[1].Text);
            Assert.Equal("Cảnh báo: Chú ý", ctx.Messages[1].ToString());
            Assert.Equal("Thông tin", ctx.Messages[0].ToString());
        }

        [Fact]
        public void Run_ServiceMessagesGoToContext()
        {
            var ctx = new ServiceContext();
            new EchoService().Run(new EchoInput(), ctx);
            Assert.Equal("Đã chạy", ctx.Messages.Single().Text);
        }

        [Fact]
        public void ServiceMessage_NullText_Empty() =>
            Assert.Equal(string.Empty, new ServiceMessage(ServiceMessageLevel.Info, null!).Text);
    }
}
