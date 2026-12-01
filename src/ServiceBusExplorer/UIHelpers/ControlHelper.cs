#region Copyright
//=======================================================================================
// Microsoft Azure Customer Advisory Team 
//
// This sample is supplemental to the technical guidance published on my personal
// blog at http://blogs.msdn.com/b/paolos/. 
// 
// Author: Paolo Salvatori
//=======================================================================================
// Copyright (c) Microsoft Corporation. All rights reserved.
// 
// LICENSED UNDER THE APACHE LICENSE, VERSION 2.0 (THE "LICENSE"); YOU MAY NOT USE THESE 
// FILES EXCEPT IN COMPLIANCE WITH THE LICENSE. YOU MAY OBTAIN A COPY OF THE LICENSE AT 
// http://www.apache.org/licenses/LICENSE-2.0
// UNLESS REQUIRED BY APPLICABLE LAW OR AGREED TO IN WRITING, SOFTWARE DISTRIBUTED UNDER THE 
// LICENSE IS DISTRIBUTED ON AN "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY 
// KIND, EITHER EXPRESS OR IMPLIED. SEE THE LICENSE FOR THE SPECIFIC LANGUAGE GOVERNING 
// PERMISSIONS AND LIMITATIONS UNDER THE LICENSE.
//=======================================================================================
#endregion

#region Using Directives

using System;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

#endregion

namespace ServiceBusExplorer.UIHelpers
{
    public static class ControlHelper 
    {     
        #region Redraw Suspend/Resume
        private const int WmSetredraw = 0xB;      
        private static readonly ConditionalWeakTable<Control, DrawingState> drawingStates =
            new ConditionalWeakTable<Control, DrawingState>();

        private sealed class DrawingState
        {
            public int Depth;
            public IntPtr Handle;
            public EventHandler HandleCreated;
        }

        public static void SuspendDrawing(this Control target)     
        {
            // TreeView already owns a nested WM_SETREDRAW counter. Raw messages
            // would bypass it when callers also use BeginUpdate/EndUpdate.
            if (target is TreeView tree)
            {
                tree.BeginUpdate();
                return;
            }
            var state = drawingStates.GetValue(target, _ => new DrawingState());
            if (state.Depth++ != 0) return;
            state.HandleCreated = (_, __) => SuspendHandle(target, state);
            target.HandleCreated += state.HandleCreated;
            // Do not create a handle just to suspend a control being constructed.
            // WM_SETREDRAW(TRUE) would also show an originally hidden window.
            SuspendHandle(target, state);
        }      

        private static void SuspendHandle(Control target, DrawingState state)
        {
            state.Handle = IntPtr.Zero;
            if (target.IsHandleCreated && target.Visible)
            {
                state.Handle = target.Handle;
                NativeMethods.SendMessage(state.Handle, WmSetredraw, 0, 0);
            }
        }
        
        public static void ResumeDrawing(this Control target) 
        { 
            ResumeDrawing(target, true); 
        }     

        public static void ResumeDrawing(this Control target, bool redraw)     
        {         
            if (target is TreeView tree)
            {
                tree.EndUpdate();
                if (redraw) tree.Invalidate();
                return;
            }
            if (!drawingStates.TryGetValue(target, out var state) || --state.Depth != 0)
                return;
            drawingStates.Remove(target);
            target.HandleCreated -= state.HandleCreated;
            if (target.IsDisposed) return;
            if (state.Handle != IntPtr.Zero && target.IsHandleCreated && target.Handle == state.Handle)
                NativeMethods.SendMessage(state.Handle, WmSetredraw, 1, 0);
            // Queue one paint after layout and theme changes have settled.
            if (redraw) target.Invalidate(true);
        }     
        #endregion 
    } 
}
