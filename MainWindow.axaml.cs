using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using VirtualizedImagesGridDemo.Compents;

namespace VirtualizedImagesGridDemo
{
    public partial class MainWindow : Window
    {
        private VirtualizedImagesGrid? _imagesGrid;

        public MainWindow()
        {
            InitializeComponent();
            this.Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            // 获取 VirtualizedImagesGrid 控件的引用
            _imagesGrid = this.FindControl<VirtualizedImagesGrid>("ImagesGrid");
            if (_imagesGrid == null)
            {
                // 如果没有找到命名的控件，尝试直接获取
                _imagesGrid = this.GetLogicalDescendants().OfType<VirtualizedImagesGrid>().FirstOrDefault();
            }

            LoadImagesFromDirectory();
        }

        private void LoadImagesFromDirectory()
        {
            try
            {
                const string imageDirectory = @"G:\照片\20240319\照片\2024春节";
                
                if (!Directory.Exists(imageDirectory))
                {
                    Directory.CreateDirectory(imageDirectory);
                    return;
                }

                // 支持的图片格式
                var imageExtensions = new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff", ".webp" };
                
                var imageFiles = Directory.GetFiles(imageDirectory, "*.*", SearchOption.AllDirectories)
                    .Where(file => imageExtensions.Contains(Path.GetExtension(file).ToLowerInvariant()))
                    .ToArray();

                var imageItems = imageFiles.Select(filePath => new ImageItem
                {
                    ImagePath = filePath
                }).ToArray();

                _imagesGrid?.BindImagesData(imageItems);
            }
            catch (Exception ex)
            {
                // 这里可以添加错误处理，比如显示消息框或日志记录
                Console.WriteLine($"加载图片时出错: {ex.Message}");
            }
        }
    }
}