using System.Windows;
using Size = System.Windows.Size;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Touchpad2Tablet.App;

public partial class MainWindow
{
    private int _tourStep;
    private Rect _tourSpot;
    private Size _tourSize;
    private Size _tourCardSize;
    private FrameworkElement? _tourTarget;
    private string? _tourHint;

    private void OfferTour()
    {
        if (IsVisible)
            Dispatcher.InvokeAsync(StartTour, DispatcherPriority.Loaded);
        else
            IsVisibleChanged += OfferOnShow;
    }

    private void OfferOnShow(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible) return;
        IsVisibleChanged -= OfferOnShow;
        OfferTour();
    }

    private void Guide_Click(object sender, RoutedEventArgs e) => StartTour();

    private void StartTour()
    {
        if (!IsVisible || Tour.IsVisible || _allowExit) return;
        HomeTab.IsSelected = true;
        HomeScroll.ScrollToTop();
        Tour.Visibility = Visibility.Visible;
        Tour.LayoutUpdated += TourLayout;
        IsVisibleChanged += TourVisibility;
        PreviewMouseDown += OnSpotClick;
        ShowStep(0);
    }

    private void TourVisibility(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible) EndTour();
    }

    private void EndTour()
    {
        Tour.LayoutUpdated -= TourLayout;
        IsVisibleChanged -= TourVisibility;
        PreviewMouseDown -= OnSpotClick;
        Tour.Visibility = Visibility.Collapsed;
        _tourTarget = null;
        if (IsVisible) GuideButton.Focus();
    }

    // The cutout lets the real control receive the click, including driver and report actions.
    private void OnSpotClick(object sender, MouseButtonEventArgs e)
    {
        if (_tourSpot.Contains(e.GetPosition(Tour))) EndTour();
    }

    private void TourSkip_Click(object sender, RoutedEventArgs e) => EndTour();
    private void TourBack_Click(object sender, RoutedEventArgs e) => ShowStep(_tourStep - 1);
    private void TourNext_Click(object sender, RoutedEventArgs e)
    {
        if (_tourStep == 2) EndTour();
        else ShowStep(_tourStep + 1);
    }

    private void Tour_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) EndTour();
        else if (e.Key == Key.Right) TourNext_Click(sender, e);
        else if (e.Key == Key.Left && _tourStep > 0) ShowStep(_tourStep - 1);
        else return;
        e.Handled = true;
    }

    private void ShowStep(int step)
    {
        _tourStep = step;
        _tourTarget = null;
        TourNumber.Text = $"{step + 1} / 3";
        TourSkip.Visibility = step == 2 ? Visibility.Hidden : Visibility.Visible;
        TourBack.Visibility = step == 0 ? Visibility.Hidden : Visibility.Visible;
        TourNext.Content = step == 2 ? L10n.T("完成") : L10n.T("下一步");
        if (step == 0) HomeScroll.ScrollToTop();
        if (step == 1) AddGameButton.BringIntoView();
        TourNext.Focus();
    }

    private void TourLayout(object? sender, EventArgs e)
    {
        if (!Tour.IsVisible || Tour.ActualWidth < 1) return;
        FrameworkElement target = _tourStep switch
        {
            1 => AddGameButton,
            2 => ReportButton,
            _ when DriverPromptBox.IsVisible => DriverPromptBox,
            _ when NextStepCard.IsVisible => NextStepCard,
            _ => StatusBadge
        };
        if (!target.IsVisible || target.ActualWidth == 0) return;
        if (target == AddGameButton)
        {
            var yInPage = target.TranslatePoint(new System.Windows.Point(), HomeScroll).Y;
            if (yInPage < 0 || yInPage + target.ActualHeight > HomeScroll.ActualHeight)
                target.BringIntoView();
        }
        var hint = target == NextStepCard ? LiveHintText.Text : null;
        var spot = new Rect(target.TranslatePoint(new System.Windows.Point(), Tour), target.RenderSize);
        spot.Inflate(5, 5);
        if (target == _tourTarget && hint == _tourHint && spot == _tourSpot && Tour.RenderSize == _tourSize
            && TourCard.RenderSize == _tourCardSize) return;
        if (target != _tourTarget || hint != _tourHint)
        {
            _tourHint = hint;
            (TourTitle.Text, TourBody.Text) = _tourStep switch
            {
                1 => (L10n.T("添加其他游戏"), L10n.T("默认支持 osu!、INARI 和 Estella。玩其他游戏时，点这里选择游戏程序。")),
                2 => (L10n.T("遇到问题，点这里"), L10n.T("切出游戏后两分钟内点「提交问题」。补充现象，核对 GitHub 草稿后再公开提交。")),
                _ when target == DriverPromptBox => (L10n.T("先准备游戏驱动"), L10n.T("点击高亮区域内的按钮，按 Windows 提示授权。")),
                _ when target == NextStepCard && hint != WaitingForGame && CurrentFirstStep().Blocking =>
                    (L10n.T("先完成这一步"), L10n.T("请按提示操作。仍然无法使用时，可点「提交问题」。")),
                _ => (L10n.T("用触摸板瞄准"), L10n.T("在游戏菜单里，先触摸左侧，抬手再触右侧。光标会直接跳到对应位置。"))
            };
        }
        _tourTarget = target;
        _tourSpot = spot;
        _tourSize = Tour.RenderSize;
        _tourCardSize = TourCard.RenderSize;
        TourShade.Data = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(_tourSize)), new RectangleGeometry(spot, 13, 13));
        TourRing.Width = spot.Width;
        TourRing.Height = spot.Height;
        Canvas.SetLeft(TourRing, spot.Left);
        Canvas.SetTop(TourRing, spot.Top);
        var x = Math.Clamp(spot.Width > _tourCardSize.Width ? spot.Left : spot.Right - _tourCardSize.Width,
            12, Math.Max(12, _tourSize.Width - _tourCardSize.Width - 12));
        var below = spot.Bottom + 12;
        var above = spot.Top - _tourCardSize.Height - 12;
        var y = below + _tourCardSize.Height <= _tourSize.Height - 8 || above < 8 ? below : above;
        Canvas.SetLeft(TourCard, x);
        Canvas.SetTop(TourCard, Math.Clamp(y, 8, Math.Max(8, _tourSize.Height - _tourCardSize.Height - 8)));
    }
}
