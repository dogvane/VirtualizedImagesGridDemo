using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace VirtualizedImagesGridDemo.Compents;

/// <summary>
/// 图片基础信息类，包含图片路径和提示文本。
/// </summary>
public class ImageItem
{
    /// <summary>
    /// 图片文件路径
    /// </summary>
    public string ImagePath { get; set; } = string.Empty;

    /// <summary>
    /// 鼠标悬停时显示的提示文本（文件名）
    /// </summary>
    public string TooltipText => System.IO.Path.GetFileName(ImagePath);
}


/// <summary>
/// 已显示图片的包装类，便于资源管理。
/// </summary>
public class DisplayedImage : IDisposable
{
    public Bitmap Image { get; }
    public Rect Bounds { get; set; }
    public string TooltipText { get; }

    public DisplayedImage(Bitmap image, Rect bounds, string tooltip)
    {
        Image = image;
        Bounds = bounds;
        TooltipText = tooltip;
    }

    public void Dispose()
    {
        Image.Dispose();
    }
}


/// <summary>
/// 虚拟化图片网格控件，支持大批量图片高效显示。
/// </summary>
/// <remarks>
/// 1. 采用虚拟化技术，仅渲染可见区域图片，极大提升性能。
/// 2. 通过 BindImagesData 绑定图片数据。
/// 3. 支持自定义图片尺寸、滚动、点击全屏等功能。
/// 4. 适用于图库、相册等大数据量场景。
/// </remarks>
public partial class VirtualizedImagesGrid : UserControl
{
    private List<ImageItem> _allItems = new(); // 所有图片数据
    private readonly List<DisplayedImage> _displayedImages = new(); // 当前已显示图片
    private Canvas? _imageCanvas; // 图片容器
    private ScrollBar? _scrollBar; // 滚动条
    private Size _currentAvailableSize; // 当前可用尺寸

    // 防抖定时器，避免频繁刷新
    private DispatcherTimer? _updateTimer;
    private const int UpdateDelayMs = 100; // 防抖延迟（毫秒）

    // 图片宽度属性
    public static readonly StyledProperty<int> ImageWidthProperty =
        AvaloniaProperty.Register<VirtualizedImagesGrid, int>(nameof(ImageWidth), 300);
    public int ImageWidth
    {
        get => GetValue(ImageWidthProperty);
        set => SetValue(ImageWidthProperty, value);
    }

    // 图片高度属性
    public static readonly StyledProperty<int> ImageHeightProperty =
        AvaloniaProperty.Register<VirtualizedImagesGrid, int>(nameof(ImageHeight), 300);
    public int ImageHeight
    {
        get => GetValue(ImageHeightProperty);
        set => SetValue(ImageHeightProperty, value);
    }

    /// <summary>
    /// 构造函数，初始化控件和定时器。
    /// </summary>
    public VirtualizedImagesGrid()
    {
        InitializeComponent();

        // 初始化防抖定时器
        _updateTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(UpdateDelayMs)
        };
        _updateTimer.Tick += (sender, e) =>
        {
            _updateTimer.Stop();
            UpdateVisibleImagesInternal();
        };

        // 获取控件引用
        _imageCanvas = this.FindControl<Canvas>("ImageCanvas");
        _scrollBar = this.FindControl<ScrollBar>("ScrollBar");
        if (_scrollBar != null)
        {
            _scrollBar.Scroll += OnScroll;
        }
    }


    /// <summary>
    /// 测量控件尺寸变化，自动刷新滚动条和图片。
    /// </summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (_currentAvailableSize != availableSize)
        {
            _currentAvailableSize = availableSize;
            UpdateScrollBar();
            UpdateVisibleImagesTimes(); // 使用防抖版本
        }
        return base.MeasureOverride(availableSize);
    }


    /// <summary>
    /// 滚动条滚动事件，触发图片刷新（防抖）。
    /// </summary>
    private void OnScroll(object? sender, ScrollEventArgs e)
    {
        UpdateVisibleImagesTimes();
    }


    /// <summary>
    /// 鼠标滚轮事件，控制滚动条。
    /// </summary>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_scrollBar != null && _scrollBar.IsVisible)
        {
            // 滚动幅度可自定义
            var scrollAmount = _scrollBar.SmallChange * 3;
            var newScrollValue = _scrollBar.Value - e.Delta.Y * scrollAmount;
            // 限制滚动范围
            _scrollBar.Value = Math.Max(_scrollBar.Minimum, Math.Min(_scrollBar.Maximum, newScrollValue));
            UpdateVisibleImagesTimes();
        }
    }


    /// <summary>
    /// 防抖刷新图片方法，避免频繁触发。
    /// </summary>
    private void UpdateVisibleImagesTimes()
    {
        if (_updateTimer == null) return;
        _updateTimer.Stop();
        _updateTimer.Start();
    }


    /// <summary>
    /// 绑定图片数据源，支持动态刷新。
    /// </summary>
    /// <param name="imageItems">图片数据集合</param>
    public void BindImagesData(IEnumerable<ImageItem> imageItems)
    {
        _allItems = imageItems.ToList();
        // 若控件未初始化，尝试重新获取
        if (_imageCanvas == null || _scrollBar == null)
        {
            _imageCanvas = this.FindControl<Canvas>("ImageCanvas");
            _scrollBar = this.FindControl<ScrollBar>("ScrollBar");
            if (_scrollBar != null)
            {
                _scrollBar.Scroll += OnScroll;
            }
        }
        UpdateScrollBar();
        UpdateVisibleImagesTimes();
    }


    /// <summary>
    /// 设置图片显示尺寸。
    /// </summary>
    public void SetImageSize(int width, int height)
    {
        ImageWidth = width;
        ImageHeight = height;
        UpdateScrollBar();
        UpdateVisibleImagesTimes();
    }


    /// <summary>
    /// 更新滚动条参数。
    /// </summary>
    private void UpdateScrollBar()
    {
        // 若控件未初始化，尝试重新获取
        if (_imageCanvas == null || _scrollBar == null)
        {
            _imageCanvas = this.FindControl<Canvas>("ImageCanvas");
            _scrollBar = this.FindControl<ScrollBar>("ScrollBar");
        }
        if (_scrollBar == null || _imageCanvas == null || _allItems.Count == 0 || _currentAvailableSize.Width <= 0) return;

        var itemsPerRow = Math.Max(1, (int)(_currentAvailableSize.Width / ImageWidth));
        var totalRows = (_allItems.Count + itemsPerRow - 1) / itemsPerRow;
        var totalHeight = totalRows * ImageHeight;

        _scrollBar.Maximum = Math.Max(0, totalHeight - _currentAvailableSize.Height);
        _scrollBar.ViewportSize = _currentAvailableSize.Height;
        _scrollBar.Visibility = _scrollBar.Maximum > 0 ? ScrollBarVisibility.Visible : ScrollBarVisibility.Hidden;
    }

    /// <summary>
    /// 刷新并显示可见区域图片。
    /// </summary>
    private void UpdateVisibleImagesInternal()
    {
        // 若控件未初始化，尝试重新获取
        if (_imageCanvas == null || _scrollBar == null)
        {
            _imageCanvas = this.FindControl<Canvas>("ImageCanvas");
            _scrollBar = this.FindControl<ScrollBar>("ScrollBar");
        }
        if (_imageCanvas == null || _scrollBar == null || _allItems.Count == 0 || _currentAvailableSize.Width <= 0)
        {
            Debug.WriteLine($"UpdateVisibleImages 跳过: Canvas={_imageCanvas != null}, ScrollBar={_scrollBar != null}, Items={_allItems.Count}, Width={_currentAvailableSize.Width}");
            return;
        }

        var scrollOffset = _scrollBar.Value;
        var itemsPerRow = Math.Max(1, (int)(_currentAvailableSize.Width / ImageWidth));

        // 计算动态间距，使图片居中分布
        var totalImageWidth = itemsPerRow * ImageWidth;
        var remainingSpace = _currentAvailableSize.Width - 20 - totalImageWidth;
        var extraSpacing = itemsPerRow > 1 ? remainingSpace / (itemsPerRow) : 0;

        var firstVisibleRow = (int)(scrollOffset / ImageHeight);
        var lastVisibleRow = (int)((scrollOffset + _currentAvailableSize.Height) / ImageHeight);

        var firstVisibleIndex = firstVisibleRow * itemsPerRow;
        var lastVisibleIndex = Math.Min(_allItems.Count - 1, (lastVisibleRow + 1) * itemsPerRow - 1);

        // 释放旧图片资源
        foreach (var displayedImage in _displayedImages)
        {
            displayedImage.Dispose();
        }
        _displayedImages.Clear();
        _imageCanvas.Children.Clear();

        if (firstVisibleIndex >= _allItems.Count) return;
        Debug.WriteLine("Begin add images");

        // 遍历可见图片索引，异步加载图片
        for (var i = firstVisibleIndex; i <= lastVisibleIndex; i++)
        {
            var item = _allItems[i];
            var row = i / itemsPerRow;
            var col = i % itemsPerRow;

            var top = row * ImageHeight - scrollOffset;
            var left = col * (ImageWidth + extraSpacing) + extraSpacing / 2;

            // 外层Border用于美化和布局
            var border = new Border
            {
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(5),
                Padding = new Thickness(5),
            };
            Canvas.SetLeft(border, left);
            Canvas.SetTop(border, top);
            _imageCanvas.Children.Add(border);

            // 异步加载图片，避免UI卡顿
            Task.Run(() =>
            {
                var memoryStream = new System.IO.MemoryStream();
                try
                {
                    using (var fileStream = new System.IO.FileStream(item.ImagePath, System.IO.FileMode.Open, System.IO.FileAccess.Read))
                    {
                        fileStream.CopyTo(memoryStream);
                    }
                    memoryStream.Position = 0;

                    Dispatcher.UIThread.Post(() =>
                    {
                        try
                        {
                            var bitmap = new Bitmap(memoryStream);
                            var displayedImage = new DisplayedImage(bitmap, new Rect(left, top, ImageWidth, ImageHeight), item.TooltipText);
                            _displayedImages.Add(displayedImage);
                            var imageControl = new Image
                            {
                                Source = displayedImage.Image,
                                Width = ImageWidth,
                                Height = ImageHeight,
                                Stretch = Stretch.Uniform,
                            };
                            ToolTip.SetTip(imageControl, displayedImage.TooltipText);
                            border.Child = imageControl;

                            // 点击图片弹出全屏查看
                            imageControl.PointerPressed += (s, e) =>
                            {
                                if (e.GetCurrentPoint(s as Control).Properties.IsLeftButtonPressed)
                                {
                                    var fullScreenView = new FullScreenImageViewer(item.ImagePath);
                                    fullScreenView.Show();
                                }
                            };
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"Error creating bitmap for {item.ImagePath}: {ex.Message}");
                            memoryStream.Dispose();
                        }
                    }, DispatcherPriority.Background);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Error loading image {item.ImagePath}: {ex.Message}");
                    memoryStream.Dispose();
                }
            });
        }
    }
}