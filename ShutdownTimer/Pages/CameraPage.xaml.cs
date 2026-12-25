using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using ShutdownTimer.Services;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media;
using Windows.Media.Capture;

namespace ShutdownTimer.Pages
{
    /// <summary>
    /// 摄像头页：枚举可用摄像头、选择要查看的摄像头并实时预览。
    /// 预览使用 MediaCapture.GetPreviewFrameAsync() → SoftwareBitmap → SoftwareBitmapSource（WinUI 3 无 CaptureElement）。
    /// </summary>
    public sealed partial class CameraPage : Page
    {
        private readonly List<DeviceInformation> _cameras = new();
        private MediaCapture? _capture;
        private SoftwareBitmapSource? _bitmapSource;
        private CancellationTokenSource? _previewCts;
        private bool _loading;

        public CameraPage()
        {
            this.InitializeComponent();
            Localizer.ApplyOnLoaded(Content as FrameworkElement);
            Loaded += CameraPage_Loaded;
            Unloaded += CameraPage_Unloaded;
        }

        private async void CameraPage_Loaded(object sender, RoutedEventArgs e) => await RefreshCamerasAsync();

        private void CameraPage_Unloaded(object sender, RoutedEventArgs e) => StopPreview();

        private async Task RefreshCamerasAsync()
        {
            _loading = true;
            try
            {
                CameraStatusText.Text = Loc.T("正在查找摄像头…");
                var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
                _cameras.Clear();
                _cameras.AddRange(devices);
                CameraBox.Items.Clear();
                foreach (var d in _cameras)
                    CameraBox.Items.Add(string.IsNullOrWhiteSpace(d.Name) ? Loc.T("摄像头") : d.Name);

                if (_cameras.Count > 0)
                {
                    CameraBox.SelectedIndex = 0;
                    CameraStatusText.Text = string.Format(Loc.T("找到 {0} 个摄像头。"), _cameras.Count);
                }
                else
                {
                    CameraStatusText.Text = Loc.T("未找到摄像头设备。请检查摄像头是否连接、被禁用，以及 Windows 隐私设置是否允许访问摄像头。");
                }
            }
            catch (Exception ex)
            {
                CameraStatusText.Text = Loc.T("查找摄像头失败：") + ex.Message;
            }
            finally
            {
                _loading = false;
            }
        }

        private async void RefreshCameras_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            await RefreshCamerasAsync();
        }

        private DeviceInformation? SelectedCamera =>
            CameraBox.SelectedIndex >= 0 && CameraBox.SelectedIndex < _cameras.Count
                ? _cameras[CameraBox.SelectedIndex] : null;

        private async void StartCamera_Click(object sender, RoutedEventArgs e) => await StartPreviewAsync();

        private void StopCamera_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            CameraStatusText.Text = Loc.T("预览已停止。");
        }

        private async void CameraBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (_capture != null) await StartPreviewAsync();
        }

        private async Task StartPreviewAsync()
        {
            DeviceInformation? camera = SelectedCamera;
            if (camera == null)
            {
                CameraStatusText.Text = Loc.T("请先选择一个摄像头。");
                return;
            }

            StopPreview();
            try
            {
                CameraStatusText.Text = string.Format(Loc.T("正在启动摄像头：{0}…"), camera.Name);
                var capture = new MediaCapture();
                var settings = new MediaCaptureInitializationSettings
                {
                    VideoDeviceId = camera.Id,
                    StreamingCaptureMode = StreamingCaptureMode.Video,
                    MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                    SharingMode = MediaCaptureSharingMode.SharedReadOnly
                };
                await capture.InitializeAsync(settings);
                _capture = capture;

                _bitmapSource = new SoftwareBitmapSource();
                PreviewImage.Source = _bitmapSource;
                PreviewPlaceholder.Visibility = Visibility.Collapsed;

                _previewCts = new CancellationTokenSource();
                _ = PreviewLoopAsync(capture, _bitmapSource, _previewCts.Token);

                CameraStatusText.Text = string.Format(Loc.T("正在预览：{0}"), camera.Name);
            }
            catch (Exception ex)
            {
                CameraStatusText.Text = Loc.T("启动摄像头失败：") + ex.Message +
                    "\n" + Loc.T("请检查 Windows 设置 → 隐私和安全性 → 摄像头，确认已允许桌面应用访问摄像头。");
                try { _capture?.Dispose(); } catch { }
                _capture = null;
            }
        }

        /// <summary>预览循环：取预览帧 → 转 BGRA8 → 更新 SoftwareBitmapSource。</summary>
        private async Task PreviewLoopAsync(MediaCapture capture, SoftwareBitmapSource source, CancellationToken ct)
        {
            int consecutiveErrors = 0;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using (VideoFrame frame = await capture.GetPreviewFrameAsync())
                    {
                        SoftwareBitmap? bmp = frame?.SoftwareBitmap;
                        if (bmp != null)
                        {
                            bool convert = bmp.BitmapPixelFormat != BitmapPixelFormat.Bgra8 ||
                                           bmp.BitmapAlphaMode != BitmapAlphaMode.Premultiplied;
                            SoftwareBitmap display = convert
                                ? SoftwareBitmap.Convert(bmp, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)
                                : bmp;
                            try
                            {
                                await source.SetBitmapAsync(display);
                            }
                            finally
                            {
                                if (convert) display.Dispose();
                            }
                            consecutiveErrors = 0;
                        }
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception)
                {
                    consecutiveErrors++;
                    if (consecutiveErrors >= 30) break;
                    await Task.Delay(50);
                }
                try { await Task.Delay(15, ct); } catch { break; }
            }
        }

        private void StopPreview()
        {
            try { _previewCts?.Cancel(); } catch { }
            try { _previewCts?.Dispose(); } catch { }
            _previewCts = null;

            if (_capture != null)
            {
                try { _capture.Dispose(); } catch { }
                _capture = null;
            }

            try { PreviewImage.Source = null; } catch { }
            _bitmapSource = null;
            PreviewPlaceholder.Visibility = Visibility.Visible;
        }
    }
}
