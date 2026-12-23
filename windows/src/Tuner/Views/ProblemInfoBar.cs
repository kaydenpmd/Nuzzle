using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Tuner.Views;

/// <summary>
/// An InfoBar for something that's wrong, at the top of the window. It's open
/// while it has a message, and collapsed otherwise, because a closed InfoBar
/// keeps its margin. It can't be closed, because it lasts only as long as its
/// problem, and its message can be selected and copied.
///
/// This is Issun's Views/ProblemInfoBar.cs, kept in step by hand, and that
/// file records where each choice comes from. One thing is only here so far.
/// An InfoBar tells screen readers its words as it opens and at no other time,
/// and only through an automation peer that it already has (WinUI's
/// InfoBar.cpp, UpdateVisibility). A collapsed one has none, so this makes the
/// peer first, and it opens again when the words change.
/// </summary>
public sealed partial class ProblemInfoBar : InfoBar
{
    public ProblemInfoBar()
    {
        IsClosable = false;
        Severity = InfoBarSeverity.Error;
        Visibility = Visibility.Collapsed;
        RegisterPropertyChangedCallback(MessageProperty, (_, _) => FollowMessage());
    }

    private void FollowMessage()
    {
        IsOpen = false;
        if (string.IsNullOrEmpty(Message))
        {
            Visibility = Visibility.Collapsed;
            return;
        }
        FrameworkElementAutomationPeer.CreatePeerForElement(this);
        Visibility = Visibility.Visible;
        IsOpen = true;
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("Message") is TextBlock message)
            message.IsTextSelectionEnabled = true;
        else
            App.Log.Write("[window] an InfoBar's template has no TextBlock named Message, so its message can't be selected");
    }
}
