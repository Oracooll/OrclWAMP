using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    // Synchronous prompts (including compatibility APIs) use the current workspace.
    // Long-running pages use the asynchronous tab mechanism instead.
    internal static class Notice
    {
        public static MessageBoxResult Show(object owner,string message,string caption=null,
            MessageBoxButton buttons=MessageBoxButton.OK,MessageBoxImage icon=MessageBoxImage.None,
            MessageBoxResult defaultResult=MessageBoxResult.None)
        {
            var host=ClassicDialog.FindShell(owner);
            caption=caption??Program.AppName;
            if(host==null){
                if(owner is Window w)return MessageBox.Show(w,message,caption,buttons,icon,defaultResult);
                var result=System.Windows.Forms.MessageBox.Show(owner as System.Windows.Forms.IWin32Window,message,
                    caption,(System.Windows.Forms.MessageBoxButtons)(int)buttons,(System.Windows.Forms.MessageBoxIcon)(int)icon);
                return (MessageBoxResult)(int)result;
            }
            if(!host.Dispatcher.CheckAccess())return host.Dispatcher.Invoke(()=>Show(owner,message,caption,buttons,icon,defaultResult));
            var dialog=new ClassicDialog{Title=caption};
            var panel=new DockPanel{Margin=new Thickness(16)};
            var heading=LabelText(caption,18,true);DockPanel.SetDock(heading,Dock.Top);panel.Children.Add(heading);
            var actions=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
            panel.Children.Add(new TextBox{Text=message,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(10)});
            dialog.Content=panel;
            bool question=buttons==MessageBoxButton.YesNo;
            if(question){
                var no=ActionButton(L("No","Не"),()=>dialog.DialogResult=false);
                actions.Children.Add(no);
                dialog.Loaded+=(s,e)=>no.Focus();
            }
            var ok=ActionButton(question?L("Yes","Да"):"OK",()=>dialog.DialogResult=true,true);
            actions.Children.Add(ok);
            if(!question)dialog.Loaded+=(s,e)=>ok.Focus();
            bool accepted=host.Prompt(dialog);
            return question?(accepted?MessageBoxResult.Yes:MessageBoxResult.No):MessageBoxResult.OK;
        }
    }

    internal sealed partial class ClassicWindow
    {
        ClassicDialog prompt;
        Border promptPane;
        internal bool Prompt(ClassicDialog dialog)
        {
            if(Dispatcher.HasShutdownStarted){dialog.Close();return false;}
            var previous=prompt;
            var frame=new DispatcherFrame();
            dialog.Closed+=(s,e)=>frame.Continue=false;
            var view=dialog.Detach(this);
            var pane=new Border{Resources=dialog.Resources,Child=view,Background=ClassicDialog.Colors.Canvas};
            var old=previous==null?null:promptPane;
            promptPane=pane;
            prompt=dialog;
            ribbon.IsEnabled=strip.IsEnabled=false;
            if(previous!=null)old.Visibility=Visibility.Collapsed;
            else activeTab.Body.Visibility=Visibility.Collapsed;
            Panel.SetZIndex(pane,1);
            pages.Children.Add(pane);
            try{
                dialog.StartTab();
                if(frame.Continue)Dispatcher.PushFrame(frame);
                return dialog.Accepted;
            }finally{
                pages.Children.Remove(pane);
                promptPane=old;
                prompt=previous;
                if(previous!=null)old.Visibility=Visibility.Visible;
                else{
                    ribbon.IsEnabled=strip.IsEnabled=true;
                    activeTab.Body.Visibility=Visibility.Visible;
                }
            }
        }
    }
}
