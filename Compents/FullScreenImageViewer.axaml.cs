using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using System;
using System.IO;

namespace VirtualizedImagesGridDemo.Compents
{
    /// <summary>
    /// 全屏图片查看器窗口，支持缩放、拖拽、双击适应、滚轮缩放等操作。
    /// </summary>
    public partial class FullScreenImageViewer : Window
    {
        private readonly Bitmap? _image; // 当前图片
        private readonly Image? _imageControl; // 图片控件
        private readonly ScaleTransform _scaleTransform; // 缩放变换
        private readonly TranslateTransform _translateTransform; // 平移变换
        private readonly TextBlock? _imageNameText; // 文件名文本
        private readonly TextBlock? _imageSizeText; // 尺寸文本
        private readonly TextBlock? _zoomRatioText; // 缩放比例文本
        private string _imageName;

        private bool _isDragging; // 是否正在拖拽
        private Point _startPoint; // 拖拽起点
        private Point _initialTranslate; // 拖拽初始平移

        /// <summary>
        /// 默认构造函数，初始化控件和变换。
        /// </summary>
        public FullScreenImageViewer()
        {
            InitializeComponent();
            _imageControl = this.FindControl<Image>("ImageViewer") ?? new Image();
            _imageNameText = this.FindControl<TextBlock>("ImageNameText") ?? new TextBlock();
            _imageSizeText = this.FindControl<TextBlock>("ImageSizeText") ?? new TextBlock();
            _zoomRatioText = this.FindControl<TextBlock>("ZoomRatioText") ?? new TextBlock();
            _imageName = string.Empty;

            _scaleTransform = new ScaleTransform();
            _translateTransform = new TranslateTransform();
            var transformGroup = new TransformGroup();
            transformGroup.Children.Add(_scaleTransform);
            transformGroup.Children.Add(_translateTransform);
            _imageControl.RenderTransform = transformGroup;
            _translateTransform.X = 0;
            _translateTransform.Y = 0;

            // 初始缩放比例为1:1
            UpdateZoomRatioText(1.0);
        }

        /// <summary>
        /// 通过图片路径构造窗口并加载图片。
        /// </summary>
        /// <param name="imagePath">图片文件路径</param>
        public FullScreenImageViewer(string imagePath) : this()
        {
            // 提取文件名
            _imageName = Path.GetFileName(imagePath);
            if (_imageNameText != null)
            {
                _imageNameText.Text = $"文件: {_imageName}";
            }

            // 使用内存流加载图片，避免文件锁定
            try
            {
                using (var fileStream = new FileStream(imagePath, FileMode.Open, FileAccess.Read))
                {
                    using (var memoryStream = new MemoryStream())
                    {
                        fileStream.CopyTo(memoryStream);
                        memoryStream.Position = 0;
                        _image = new Bitmap(memoryStream);
                    }
                }

                if (_imageControl != null)
                {
                    _imageControl.Source = _image;
                    _imageControl.Stretch = Stretch.None; // 保持图片比例

                    var windowSize = this.Bounds.Size;
                    var imageSize = _image.Size;
                    var baseScaleX = windowSize.Width / imageSize.Width;
                    var baseScaleY = windowSize.Height / imageSize.Height;
                    var baseScale = Math.Min(baseScaleX, baseScaleY);
                    _imageControl.Width = imageSize.Width;
                    _imageControl.Height = imageSize.Height;

                    // 全屏居中显示图片
                    _translateTransform.X = 0;
                    _translateTransform.Y = 0;
                    _scaleTransform.ScaleX = baseScale;
                    _scaleTransform.ScaleY = baseScale;

                    // 更新图片尺寸信息
                    if (_image != null)
                    {
                        if (_imageSizeText != null)
                        {
                            _imageSizeText.Text = $"尺寸: {_image.Size.Width} × {_image.Size.Height}";
                        }
                        // 初始化缩放比例为适应屏幕，稍后OnOpened会再次适配
                        UpdateZoomRatioText(baseScale);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading image: {ex.Message}");
                Close();
            }
        }


        /// <summary>
        /// 更新缩放比例文本显示。
        /// </summary>
        /// <param name="scale">当前缩放比例</param>
        private void UpdateZoomRatioText(double scale)
        {
            if (_zoomRatioText != null)
            {
                int percentage = (int)(scale * 100);
                _zoomRatioText.Text = $"缩放: {percentage}%";
            }
        }


        /// <summary>
        /// 图片自适应窗口大小，自动缩放并居中。
        /// </summary>
        private void FitImageToScreen()
        {
            if (_image == null || _imageControl == null) return;

            var windowSize = this.Bounds.Size;
            var imageSize = _image.Size;

            // 计算缩放比例
            var baseScaleX = windowSize.Width / imageSize.Width;
            var baseScaleY = windowSize.Height / imageSize.Height;
            var baseScale = Math.Min(baseScaleX, baseScaleY);

            // 设置图片原始尺寸
            _imageControl.Width = imageSize.Width;
            _imageControl.Height = imageSize.Height;

            // 若图片大于窗口则缩放，否则1:1
            if (baseScale < 1.0)
            {
                _scaleTransform.ScaleX = baseScale;
                _scaleTransform.ScaleY = baseScale;
                _translateTransform.X = 0;
                _translateTransform.Y = 0;
                UpdateZoomRatioText(baseScale);
            }
            else
            {
                _scaleTransform.ScaleX = 1.0;
                _scaleTransform.ScaleY = 1.0;
                UpdateZoomRatioText(1.0);
            }
        }


        /// <summary>
        /// 按下ESC关闭窗口。
        /// </summary>
        private void Window_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }


        /// <summary>
        /// 鼠标按下事件，支持双击适应/1:1，单击拖拽。
        /// </summary>
        private void Window_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (_image == null) return;

            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                if (e.ClickCount == 2)
                {
                    // 双击切换适应/1:1
                    if (_scaleTransform.ScaleX == 1.0 && _scaleTransform.ScaleY == 1.0)
                        FitImageToScreen();
                    else
                    {
                        _scaleTransform.ScaleX = 1;
                        _scaleTransform.ScaleY = 1;
                        UpdateZoomRatioText(1.0);
                    }
                }
                else
                {
                    // 开始拖动
                    _isDragging = true;
                    _startPoint = e.GetPosition(this);
                    _initialTranslate = new Point(_translateTransform.X, _translateTransform.Y);
                    e.Handled = true;
                }
            }
        }


        /// <summary>
        /// 鼠标移动事件，拖拽图片。
        /// </summary>
        private void Window_PointerMoved(object? sender, PointerEventArgs e)
        {
            if (_isDragging)
            {
                var currentPoint = e.GetPosition(this);
                var delta = currentPoint - _startPoint;
                _translateTransform.X = _initialTranslate.X + delta.X;
                _translateTransform.Y = _initialTranslate.Y + delta.Y;
                UpdateZoomRatioText(_scaleTransform.ScaleX);
            }
        }

        /// <summary>
        /// 鼠标释放事件，结束拖拽。
        /// </summary>
        private void Window_PointerReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton == MouseButton.Left)
            {
                _isDragging = false;
            }
        }


        /// <summary>
        /// 鼠标滚轮缩放图片，支持居中缩放。
        /// </summary>
        private void Window_PointerWheelChanged(object? sender, PointerWheelEventArgs e)
        {
            if (_image == null) return;

            var scale = _scaleTransform.ScaleX;
            var newScale = scale + e.Delta.Y * 0.1;
            newScale = Math.Max(0.1, newScale); // 限制最小缩放

            // 获取图片当前中心点
            var imageWidth = _image.Size.Width;
            var imageHeight = _image.Size.Height;
            var currentLeft = _translateTransform.X;
            var currentTop = _translateTransform.Y;
            var px = (newScale - scale) * imageWidth / 2.0;
            var py = (newScale - scale) * imageHeight / 2.0;
            var currentCenterX = px + currentLeft + (imageWidth * scale) / 2;
            var currentCenterY = py + currentTop + (imageHeight * scale) / 2;
            var newWidth = imageWidth * newScale;
            var newHeight = imageHeight * newScale;
            var newLeft = currentCenterX - newWidth / 2;
            var newTop = currentCenterY - newHeight / 2;

            // 应用新的缩放和位置
            _scaleTransform.ScaleX = newScale;
            _scaleTransform.ScaleY = newScale;
            _translateTransform.X = newLeft;
            _translateTransform.Y = newTop;
            UpdateZoomRatioText(newScale);
        }


        /// <summary>
        /// 关闭窗口时释放图片资源。
        /// </summary>
        protected override void OnClosed(EventArgs e)
        {
            _image?.Dispose();
            base.OnClosed(e);
        }

        /// <summary>
        /// 窗口打开后自动适配图片。
        /// </summary>
        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            FitImageToScreen();
        }
    }
}
