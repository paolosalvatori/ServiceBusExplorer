using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using ServiceBusExplorer.UIHelpers;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    [Collection("Theme UI")]
    public class TreeViewRedrawTests
    {
        [Fact]
        public void NestedDrawingScopeDoesNotReenableRedrawDuringOuterUpdate()
        {
            RunOnSta(() =>
            {
                using (var tree = new RedrawTreeView())
                {
                    var handle = tree.Handle;
                    tree.RedrawMessages.Clear();
                    tree.BeginUpdate();
                    tree.SuspendDrawing();
                    tree.BeginUpdate();
                    tree.Nodes.Add("Connection").Nodes.Add("Queues");
                    tree.EndUpdate();
                    tree.ResumeDrawing();

                    Assert.Equal(new[] { false }, tree.RedrawMessages);

                    tree.EndUpdate();
                    Assert.Equal(new[] { false, true }, tree.RedrawMessages);
                    Assert.Equal("Queues", tree.Nodes[0].Nodes[0].Text);
                }
            });
        }

        [Fact]
        public void DrawingScopeWithoutOuterUpdateRestoresRedraw()
        {
            RunOnSta(() =>
            {
                using (var tree = new RedrawTreeView())
                {
                    var handle = tree.Handle;
                    tree.RedrawMessages.Clear();
                    tree.SuspendDrawing();
                    tree.Nodes.Add("Connection");
                    tree.ResumeDrawing(false);

                    Assert.Equal(new[] { false, true }, tree.RedrawMessages);
                }
            });
        }

        private sealed class RedrawTreeView : TreeView
        {
            public List<bool> RedrawMessages { get; } = new List<bool>();
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0xB)
                    RedrawMessages.Add(message.WParam != IntPtr.Zero);
                base.WndProc(ref message);
            }
        }

        private static void RunOnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception exception) { failure = exception; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
