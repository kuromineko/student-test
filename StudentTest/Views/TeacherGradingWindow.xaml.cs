using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using QRCoder;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class StudentScoreModel
    {
        public string StudentId { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public double Score { get; set; }
        public bool IsGraded { get; set; }
        public string DisplayScore => IsGraded ? Score.ToString() : "-";
    }

    public partial class TeacherGradingWindow : System.Windows.Window
    {
        private const long MaxMobileUploadBytes = 15 * 1024 * 1024; // 15 MB

        private readonly string _dbPath;
        private readonly TeacherSubjectModel? _initialSubject;
        private readonly string _schoolName;
        private readonly ImageSource? _schoolLogo;
        private readonly string _teacherName;

        private TeacherSubjectModel? _currentSubject;
        private List<StudentScoreModel> _students = new();
        private System.Windows.Point? _lastDragPoint;

        private HttpListener? _httpListener;
        private bool _isMobileServerRunning = false;
        private string _serverUrl = string.Empty;
        private bool _isWindowClosed = false;

        // ระบบกล้อง Webcam
        private readonly object _webcamLock = new();
        private CancellationTokenSource? _webcamCts;
        private Mat? _latestWebcamFrame;

        public TeacherGradingWindow(string dbPath, TeacherSubjectModel? subject, string schoolName = "โรงเรียนทดสอบระบบ", ImageSource? schoolLogo = null, string teacherName = "ไม่ระบุ")
        {
            InitializeComponent();
            _dbPath = dbPath;
            _initialSubject = subject;
            _schoolName = schoolName;
            _schoolLogo = schoolLogo;
            _teacherName = teacherName;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            InitializeResultTable();
            if (_initialSubject != null)
            {
                _currentSubject = _initialSubject;
                TxtSubjectInfo.Text = $"วิชา: {_currentSubject.SubjectName} ({_currentSubject.SubjectCode}) ระดับชั้น {_currentSubject.ClassLevel}";
            }
            LoadAllSubjects();
            if (_currentSubject != null && _students.Count == 0)
            {
                UpdateSheetQuestionOptions();
                LoadStudents();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _isWindowClosed = true;
            StopMobileServer();
            StopWebcam();
            base.OnClosed(e);
        }

        // ==========================================
        // ระบบ Mobile Web Server & ตั้งค่า Firewall
        // ==========================================
        private void BtnModeMobile_Click(object sender, RoutedEventArgs e)
        {
            StopWebcam();

            PreviewScrollViewer.Visibility = Visibility.Collapsed;
            PanelZoomControls.Visibility = Visibility.Collapsed;
            TxtPreviewStatus.Visibility = Visibility.Collapsed;
            PanelMobileServer.Visibility = Visibility.Visible;

            if (!_isMobileServerRunning)
            {
                StartMobileServer();
            }
        }

        private static string GetLocalIPAddress()
        {
            try
            {
                using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                socket.Connect("8.8.8.8", 65530);
                if (socket.LocalEndPoint is IPEndPoint endPoint)
                {
                    return endPoint.Address.ToString();
                }
            }
            catch
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork) return ip.ToString();
                }
            }
            return "localhost";
        }

        private void StartMobileServer()
        {
            string localIp = GetLocalIPAddress();
            int port = 8090;
            string listenPrefix = $"http://+:{port}/";
            _serverUrl = $"http://{localIp}:{port}/";

            try
            {
                _httpListener = new HttpListener();
                _httpListener.Prefixes.Add(listenPrefix);
                _httpListener.Start();
                _isMobileServerRunning = true;

                TxtServerIp.Text = _serverUrl;
                GenerateQRCode(_serverUrl);
                Task.Run(() => ListenForMobileRequests());
            }
            catch (HttpListenerException)
            {
                MessageBox.Show("ระบบเครือข่ายยังไม่ได้รับอนุญาต (ติด Firewall)\nกรุณากดปุ่ม 'ซ่อมแซมเครือข่าย' สีแดงที่หน้าจอครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                _isMobileServerRunning = false;
            }
        }

        private void BtnFixFirewall_Click(object sender, RoutedEventArgs e)
        {
            int port = 8090;
            string listenPrefix = $"http://+:{port}/";

            if (MessageBox.Show("ระบบจะทำการขอสิทธิ์ Administrator เพื่อตั้งค่าเปิดพอร์ต Firewall (8090) ให้มือถือเชื่อมต่อเข้ามาได้\n\nยืนยันการตั้งค่าหรือไม่?", "ขออนุญาตตั้งค่าเครือข่าย", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                string batPath = Path.Combine(Path.GetTempPath(), "FixOMRFirewall.bat");
                try
                {
                    string batContent = "@echo off\r\n" +
                                        "echo ==========================================\r\n" +
                                        "echo StudentTest OMR - Network & Firewall Setup\r\n" +
                                        "echo ==========================================\r\n" +
                                        "echo.\r\n" +
                                        $"echo 1. Opening Firewall Port {port}...\r\n" +
                                        $"netsh advfirewall firewall add rule name=\"StudentTest_OMR_Mobile_Port\" dir=in action=allow protocol=TCP localport={port}\r\n" +
                                        "echo.\r\n" +
                                        "echo 2. Granting HTTP Server Permissions...\r\n" +
                                        $"netsh http add urlacl url={listenPrefix} user=\"BUILTIN\\Users\"\r\n" +
                                        "echo.\r\n" +
                                        "echo Done! Press any key to close this window.\r\n" +
                                        "pause\r\n";

                    // ใช้ ASCII เพื่อไม่ติดปัญหา Encoding 874 บน .NET 10
                    File.WriteAllText(batPath, batContent, Encoding.ASCII);

                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = batPath,
                        Verb = "runas",
                        UseShellExecute = true,
                        CreateNoWindow = false
                    };

                    using var process = Process.Start(psi);
                    process?.WaitForExit();

                    MessageBox.Show("ตั้งค่าเครือข่ายเรียบร้อยแล้ว!\nลองสแกน QR Code จากมือถือใหม่อีกครั้งครับ", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                    if (!_isMobileServerRunning) StartMobileServer();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"คุณปฏิเสธการให้สิทธิ์ หรือเกิดข้อผิดพลาด\n{ex.Message}", "ล้มเหลว", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    try { if (File.Exists(batPath)) File.Delete(batPath); } catch { }
                }
            }
        }

        private void StopMobileServer()
        {
            _isMobileServerRunning = false;
            if (_httpListener != null)
            {
                try { _httpListener.Stop(); _httpListener.Close(); } catch { }
                _httpListener = null;
            }
        }

        private void GenerateQRCode(string url)
        {
            try
            {
                using QRCodeGenerator qrGenerator = new QRCodeGenerator();
                using QRCodeData qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
                using QRCode qrCode = new QRCode(qrCodeData);
                using System.Drawing.Bitmap qrBitmap = qrCode.GetGraphic(20);
                using MemoryStream memory = new MemoryStream();

                qrBitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                memory.Position = 0;

                BitmapImage bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.StreamSource = memory;
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.EndInit();
                bitmapImage.Freeze();
                ImgQrCode.Source = bitmapImage;
            }
            catch { }
        }

        private async Task ListenForMobileRequests()
        {
            while (_isMobileServerRunning && _httpListener != null)
            {
                try
                {
                    HttpListenerContext context = await _httpListener.GetContextAsync();
                    HttpListenerRequest request = context.Request;
                    HttpListenerResponse response = context.Response;

                    if (request.HttpMethod == "GET")
                    {
                        string html = GetMobileHtmlPage();
                        byte[] buffer = Encoding.UTF8.GetBytes(html);
                        response.ContentType = "text/html; charset=utf-8";
                        response.ContentLength64 = buffer.Length;
                        await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                        response.OutputStream.Close();
                    }
                    else if (request.HttpMethod == "POST" && request.Url?.AbsolutePath == "/upload")
                    {
                        if (request.ContentLength64 > MaxMobileUploadBytes)
                        {
                            response.StatusCode = 413;
                            response.OutputStream.Close();
                            continue;
                        }

                        string base64Data;
                        using (var reader = new StreamReader(request.InputStream))
                        {
                            base64Data = await reader.ReadToEndAsync();
                        }

                        var parts = base64Data.Split(',');
                        if (parts.Length <= 1)
                        {
                            response.StatusCode = 400;
                            response.OutputStream.Close();
                            continue;
                        }

                        byte[] imgBytes = Convert.FromBase64String(parts[1]);
                        string tempPath = Path.Combine(Path.GetTempPath(), $"studenttest_scan_{DateTime.Now.Ticks}.jpg");
                        await File.WriteAllBytesAsync(tempPath, imgBytes);

                        // ตอบกลับมือถือทันที ไม่ต้องรอ MessageBox บนคอมพิวเตอร์
                        byte[] resBuffer = Encoding.UTF8.GetBytes("SUCCESS");
                        response.ContentType = "text/plain; charset=utf-8";
                        response.ContentLength64 = resBuffer.Length;
                        await response.OutputStream.WriteAsync(resBuffer, 0, resBuffer.Length);
                        response.OutputStream.Close();

                        if (!_isWindowClosed)
                        {
                            _ = Dispatcher.BeginInvoke(() =>
                            {
                                if (_isWindowClosed) return;

                                PanelMobileServer.Visibility = Visibility.Collapsed;
                                PreviewScrollViewer.Visibility = Visibility.Visible;
                                PanelZoomControls.Visibility = Visibility.Visible;
                                TxtPreviewStatus.Visibility = Visibility.Visible;
                                TxtPreviewStatus.Text = "กำลังวิเคราะห์ภาพ...";

                                try
                                {
                                    AnalyzeAnswerSheet(tempPath);
                                }
                                catch (Exception ex)
                                {
                                    MessageBox.Show("อ่านภาพล้มเหลว: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                                }
                                finally
                                {
                                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                                }
                            });
                        }
                        else
                        {
                            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                        }
                    }
                    else
                    {
                        response.StatusCode = 404;
                        response.OutputStream.Close();
                    }
                }
                catch { }
            }
        }

        private static string GetMobileHtmlPage()
        {
            return @"
            <!DOCTYPE html>
            <html lang='th'>
            <head>
                <meta charset='UTF-8'>
                <meta name='viewport' content='width=device-width, initial-scale=1.0'>
                <title>StudentTest Scanner</title>
                <style>
                    body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; text-align: center; background: #EEF2F6; padding: 20px; color: #1E293B; }
                    .card { background: white; padding: 22px; border-radius: 6px; border: 1px solid #C5D2E0; max-width: 440px; margin: 0 auto; }
                    .header { display: flex; align-items: center; justify-content: center; gap: 8px; color: #1B3B6F; margin-bottom: 6px; }
                    .btn { display: inline-flex; align-items: center; justify-content: center; gap: 8px; background: #1E7E4A; color: white; padding: 14px 24px; font-size: 16px; font-weight: bold; border: 1px solid #155D36; border-radius: 4px; width: 100%; margin-top: 16px; cursor: pointer; }
                    .upload-btn { background: #24569A; border-color: #163A6C; margin-top: 12px; }
                    #preview { max-width: 100%; margin-top: 16px; border-radius: 4px; display: none; border: 1px solid #C5D2E0; }
                </style>
            </head>
            <body>
                <div class='card'>
                    <div class='header'>
                        <svg width='24' height='24' viewBox='0 0 24 24' fill='#1B3B6F'><path d='M4,4H7L9,2H15L17,4H20A2,2 0 0,1 22,6V18A2,2 0 0,1 20,20H4A2,2 0 0,1 2,18V6A2,2 0 0,1 4,4M12,7A5,5 0 0,0 7,12A5,5 0 0,0 12,17A5,5 0 0,0 17,12A5,5 0 0,0 12,7M12,9A3,3 0 0,1 15,12A3,3 0 0,1 12,15A3,3 0 0,1 9,12A3,3 0 0,1 12,9Z'/></svg>
                        <h2 style='margin:0;'>StudentTest OMR Scanner</h2>
                    </div>
                    <p style='color: #5A6A7E; font-size: 14px;'>ถ่ายรูปกระดาษคำตอบให้เห็นกรอบตารางชัดเจนทั้งหน้า</p>

                    <input type='file' id='cameraInput' accept='image/*' capture='environment' style='display:none;'>
                    <button class='btn' onclick=""document.getElementById('cameraInput').click()"">
                        <svg width='18' height='18' viewBox='0 0 24 24' fill='white'><path d='M4,4H7L9,2H15L17,4H20A2,2 0 0,1 22,6V18A2,2 0 0,1 20,20H4A2,2 0 0,1 2,18V6A2,2 0 0,1 4,4M12,9A3,3 0 0,1 15,12A3,3 0 0,1 12,15A3,3 0 0,1 9,12A3,3 0 0,1 12,9Z'/></svg>
                        เปิดกล้องถ่ายภาพ
                    </button>

                    <img id='preview' />
                    <button class='btn upload-btn' id='btnSend' style='display:none;' onclick='uploadImage()'>
                        <svg width='18' height='18' viewBox='0 0 24 24' fill='white'><path d='M9,16V10H5L12,3L19,10H15V16H9M5,20V18H19V20H5Z'/></svg>
                        ส่งภาพเข้าคอมพิวเตอร์
                    </button>
                </div>

                <script>
                    let fileToUpload = null;
                    document.getElementById('cameraInput').addEventListener('change', function(e) {
                        if(e.target.files.length > 0) {
                            fileToUpload = e.target.files[0];
                            document.getElementById('preview').src = URL.createObjectURL(fileToUpload);
                            document.getElementById('preview').style.display = 'block';
                            document.getElementById('btnSend').style.display = 'inline-flex';
                        }
                    });

                    function uploadImage() {
                        if(!fileToUpload) return;
                        let btn = document.getElementById('btnSend');
                        btn.innerText = 'กำลังส่งข้อมูล...';
                        btn.style.background = '#C87A19';
                        btn.disabled = true;

                        let reader = new FileReader();
                        reader.readAsDataURL(fileToUpload);
                        reader.onload = function() {
                            fetch('/upload', {
                                method: 'POST',
                                body: reader.result
                            }).then(res => {
                                if (!res.ok) throw new Error('HTTP ' + res.status);
                                btn.innerText = 'ส่งรูปภาพสำเร็จ';
                                btn.style.background = '#1E7E4A';
                                setTimeout(() => {
                                    btn.innerText = 'ส่งภาพต่อไป';
                                    btn.style.background = '#24569A';
                                    btn.disabled = false;
                                }, 1500);
                            }).catch(err => {
                                alert('การส่งข้อมูลล้มเหลว โปรดตรวจสอบการเชื่อมต่อเครือข่าย WiFi');
                                btn.innerText = 'ลองส่งใหม่อีกครั้ง';
                                btn.style.background = '#B83227';
                                btn.disabled = false;
                            });
                        };
                    }
                </script>
            </body>
            </html>";
        }

        // ==========================================
        // ระบบกล้อง Webcam (OpenCV)
        // ==========================================
        private void BtnModeWebcam_Click(object sender, RoutedEventArgs e)
        {
            PanelMobileServer.Visibility = Visibility.Collapsed;
            PreviewScrollViewer.Visibility = Visibility.Visible;
            PanelZoomControls.Visibility = Visibility.Visible;
            TxtPreviewStatus.Visibility = Visibility.Visible;
            TxtPreviewStatus.Text = "กำลังเชื่อมต่อกล้อง Webcam...";

            StopWebcam();

            _webcamCts = new CancellationTokenSource();
            var token = _webcamCts.Token;

            Task.Run(() =>
            {
                using var capture = new VideoCapture(0, VideoCaptureAPIs.DSHOW);
                if (!capture.IsOpened())
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (_isWindowClosed) return;
                        PanelWebcamControls.Visibility = Visibility.Collapsed;
                        TxtPreviewStatus.Text = "ไม่พบกล้อง Webcam ที่เชื่อมต่ออยู่";
                        MessageBox.Show("ไม่พบกล้อง Webcam หรือกล้องถูกใช้งานโดยโปรแกรมอื่นอยู่ครับ", "ไม่สามารถเปิดกล้องได้", MessageBoxButton.OK, MessageBoxImage.Warning);
                    });
                    return;
                }

                Dispatcher.BeginInvoke(() =>
                {
                    if (_isWindowClosed) return;
                    TxtPreviewStatus.Visibility = Visibility.Collapsed;
                    PanelWebcamControls.Visibility = Visibility.Visible;
                    BtnZoomReset_Click(null, null);
                });

                using var frame = new Mat();
                while (!token.IsCancellationRequested && !_isWindowClosed)
                {
                    if (!capture.Read(frame) || frame.Empty())
                    {
                        Thread.Sleep(50);
                        continue;
                    }

                    lock (_webcamLock)
                    {
                        _latestWebcamFrame?.Dispose();
                        _latestWebcamFrame = frame.Clone();
                    }

                    using var previewClone = frame.Clone();
                    Dispatcher.Invoke(() =>
                    {
                        if (!_isWindowClosed && !token.IsCancellationRequested)
                        {
                            ImgPreview.Source = previewClone.ToWriteableBitmap();
                        }
                    });

                    Thread.Sleep(33);
                }
            }, token);
        }

        private void BtnCaptureWebcam_Click(object sender, RoutedEventArgs e)
        {
            Mat? captured = null;
            lock (_webcamLock)
            {
                if (_latestWebcamFrame != null && !_latestWebcamFrame.Empty())
                {
                    captured = _latestWebcamFrame.Clone();
                }
            }

            if (captured == null)
            {
                MessageBox.Show("ยังไม่ได้รับภาพจากกล้อง กรุณารอสักครู่แล้วลองใหม่", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            StopWebcam();
            using (captured)
            {
                try
                {
                    AnalyzeAnswerSheetFromMat(captured);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("เกิดข้อผิดพลาดในการประมวลผลภาพจากกล้อง: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnStopWebcam_Click(object sender, RoutedEventArgs e)
        {
            StopWebcam();
            TxtPreviewStatus.Visibility = Visibility.Visible;
            TxtPreviewStatus.Text = "ปิดกล้อง Webcam แล้ว";
        }

        private void StopWebcam()
        {
            if (_webcamCts != null)
            {
                try { _webcamCts.Cancel(); } catch { }
                _webcamCts.Dispose();
                _webcamCts = null;
            }

            lock (_webcamLock)
            {
                _latestWebcamFrame?.Dispose();
                _latestWebcamFrame = null;
            }

            if (!_isWindowClosed && PanelWebcamControls != null)
            {
                PanelWebcamControls.Visibility = Visibility.Collapsed;
            }
        }

        // ==========================================
        // ระบบควบคุมการ Zoom & Pan
        // ==========================================
        private void BtnZoomIn_Click(object? sender, RoutedEventArgs? e) { if (ImgScale != null) { ImgScale.ScaleX += 0.2; ImgScale.ScaleY += 0.2; } }
        private void BtnZoomOut_Click(object? sender, RoutedEventArgs? e) { if (ImgScale != null && ImgScale.ScaleX > 0.4) { ImgScale.ScaleX -= 0.2; ImgScale.ScaleY -= 0.2; } }
        private void BtnZoomReset_Click(object? sender, RoutedEventArgs? e) { if (ImgScale != null && PreviewScrollViewer != null) { ImgScale.ScaleX = 1.0; ImgScale.ScaleY = 1.0; PreviewScrollViewer.ScrollToHorizontalOffset(0); PreviewScrollViewer.ScrollToVerticalOffset(0); } }
        private void PreviewScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e) { if (Keyboard.Modifiers == ModifierKeys.Control) { if (e.Delta > 0) BtnZoomIn_Click(null, null); else BtnZoomOut_Click(null, null); e.Handled = true; } }

        private void PreviewScrollViewer_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (ImgPreview.Source != null && sender is ScrollViewer scrollViewer)
            {
                _lastDragPoint = e.GetPosition(scrollViewer);
                scrollViewer.CaptureMouse();
                scrollViewer.Cursor = Cursors.SizeAll;
            }
        }

        private void PreviewScrollViewer_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer && _lastDragPoint.HasValue && scrollViewer.IsMouseCaptured)
            {
                System.Windows.Point posNow = e.GetPosition(scrollViewer);
                double dX = posNow.X - _lastDragPoint.Value.X;
                double dY = posNow.Y - _lastDragPoint.Value.Y;
                scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - dX);
                scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - dY);
                _lastDragPoint = posNow;
            }
        }

        private void PreviewScrollViewer_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                scrollViewer.ReleaseMouseCapture();
                _lastDragPoint = null;
                scrollViewer.Cursor = Cursors.Hand;
            }
        }

        private void LoadAllSubjects()
        {
            List<TeacherSubjectModel> subjects = new List<TeacherSubjectModel>();
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = "SELECT ProjectId, SubjectCode, SubjectName, ClassLevel, COALESCE(TotalQuestions, 0) AS TotalQuestions FROM ExamSubjects ORDER BY ProjectId DESC, SubjectCode";
                using var command = new SqliteCommand(query, connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    subjects.Add(new TeacherSubjectModel
                    {
                        ProjectId = Convert.ToInt32(reader["ProjectId"]),
                        SubjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty,
                        SubjectName = reader["SubjectName"]?.ToString() ?? string.Empty,
                        ClassLevel = reader["ClassLevel"]?.ToString() ?? string.Empty,
                        TotalQuestions = Convert.ToInt32(reader["TotalQuestions"])
                    });
                }
            }
            catch { }

            if (subjects.Count == 0 && _initialSubject != null) subjects.Add(_initialSubject);
            CmbSubjects.ItemsSource = subjects;

            if (_initialSubject != null)
            {
                var match = subjects.FirstOrDefault(s =>
                    s.SubjectCode == _initialSubject.SubjectCode &&
                    (s.ClassLevel == _initialSubject.ClassLevel || string.IsNullOrEmpty(_initialSubject.ClassLevel)));
                CmbSubjects.SelectedItem = match ?? subjects.FirstOrDefault();
            }
            else if (subjects.Count > 0)
            {
                CmbSubjects.SelectedIndex = 0;
            }
        }

        private void CmbSubjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbSubjects.SelectedItem is TeacherSubjectModel selected)
            {
                _currentSubject = selected;
                TxtSubjectInfo.Text = $"วิชา: {_currentSubject.SubjectName} ({_currentSubject.SubjectCode}) ระดับชั้น {_currentSubject.ClassLevel}";
                UpdateSheetQuestionOptions();
                LoadStudents();
            }
        }

        private void UpdateSheetQuestionOptions()
        {
            if (CmbSheetQuestions == null) return;

            int totalQ = _currentSubject != null && _currentSubject.TotalQuestions > 0
                ? Math.Min(_currentSubject.TotalQuestions, 100)
                : 50;
            int autoCols = Math.Max(1, (int)Math.Ceiling(totalQ / 25.0));

            CmbSheetQuestions.Items.Clear();
            CmbSheetQuestions.Items.Add(new ComboBoxItem
            {
                Tag = totalQ,
                Content = $"ตามจำนวนข้อจริง ({totalQ} ข้อ · {autoCols} คอลัมน์)"
            });

            int[] presets = { 10, 20, 25, 50, 80, 100 };
            foreach (int p in presets)
            {
                if (p >= totalQ && p != totalQ)
                {
                    int cols = Math.Max(1, (int)Math.Ceiling(p / 25.0));
                    CmbSheetQuestions.Items.Add(new ComboBoxItem
                    {
                        Tag = p,
                        Content = $"แบบ {p} ข้อ ({cols} คอลัมน์)"
                    });
                }
            }

            CmbSheetQuestions.Items.Add(new ComboBoxItem
            {
                Tag = "custom",
                Content = "กำหนดเอง (1–100 ข้อ)"
            });

            if (TxtCustomSheetQuestions != null)
            {
                TxtCustomSheetQuestions.Text = Math.Max(totalQ, 25).ToString();
            }
            if (PnlCustomSheetQuestions != null)
            {
                PnlCustomSheetQuestions.Visibility = Visibility.Collapsed;
            }

            CmbSheetQuestions.SelectedIndex = 0;
        }

        private void CmbSheetQuestions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            bool isCustom = CmbSheetQuestions?.SelectedItem is ComboBoxItem sel &&
                            string.Equals(sel.Tag?.ToString(), "custom", StringComparison.OrdinalIgnoreCase);
            if (PnlCustomSheetQuestions != null)
            {
                PnlCustomSheetQuestions.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            }
            if (isCustom)
            {
                UpdateCustomSheetHint();
            }
        }

        private void TxtCustomSheetQuestions_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCustomSheetHint();
        }

        private void UpdateCustomSheetHint()
        {
            if (TxtCustomSheetQuestions == null || TxtCustomSheetHint == null) return;
            int minQ = _currentSubject != null && _currentSubject.TotalQuestions > 0 ? Math.Min(_currentSubject.TotalQuestions, 100) : 1;
            int val = int.TryParse(TxtCustomSheetQuestions.Text.Trim(), out int n) ? Math.Clamp(Math.Max(minQ, n), 1, 100) : minQ;
            int cols = Math.Max(1, (int)Math.Ceiling(val / 25.0));
            TxtCustomSheetHint.Text = $"ข้อ ({cols} คอลัมน์)";
        }

        private int GetSelectedSheetQuestions(int actualTotalQuestions)
        {
            if (CmbSheetQuestions?.SelectedItem is ComboBoxItem item)
            {
                if (item.Tag is int sheetQ)
                {
                    return Math.Clamp(Math.Max(actualTotalQuestions, sheetQ), 1, 100);
                }
                if (string.Equals(item.Tag?.ToString(), "custom", StringComparison.OrdinalIgnoreCase) &&
                    TxtCustomSheetQuestions != null &&
                    int.TryParse(TxtCustomSheetQuestions.Text.Trim(), out int customQ))
                {
                    return Math.Clamp(Math.Max(actualTotalQuestions, customQ), 1, 100);
                }
            }
            return actualTotalQuestions;
        }

        private void InitializeResultTable()
        {
            SchoolDatabaseService.EnsureSchema(_dbPath);
        }

        private void LoadStudents()
        {
            _students = new List<StudentScoreModel>();
            if (_currentSubject == null) return;

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    string query = "SELECT StudentId, StudentName, Level FROM Students WHERE Level = @level ORDER BY Room, StudentId";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@level", _currentSubject.ClassLevel);
                        using var reader = command.ExecuteReader();
                        while (reader.Read())
                        {
                            _students.Add(new StudentScoreModel
                            {
                                StudentId = reader["StudentId"]?.ToString() ?? string.Empty,
                                StudentName = reader["StudentName"]?.ToString() ?? "ไม่ระบุชื่อ",
                                Level = reader["Level"]?.ToString() ?? string.Empty,
                                Score = 0,
                                IsGraded = false
                            });
                        }
                    }

                    string scoreQuery = @"
                        SELECT StudentId, Score
                        FROM ExamResults
                        WHERE SubjectCode = @code
                          AND (ProjectId = @projectId OR ProjectId = 0)";
                    using (var cmd2 = new SqliteCommand(scoreQuery, connection))
                    {
                        cmd2.Parameters.AddWithValue("@code", _currentSubject.SubjectCode);
                        cmd2.Parameters.AddWithValue("@projectId", _currentSubject.ProjectId);
                        using var reader2 = cmd2.ExecuteReader();
                        while (reader2.Read())
                        {
                            string sId = reader2["StudentId"]?.ToString() ?? string.Empty;
                            var stu = _students.FirstOrDefault(s => s.StudentId == sId);
                            if (stu != null)
                            {
                                stu.Score = Convert.ToDouble(reader2["Score"]);
                                stu.IsGraded = true;
                            }
                        }
                    }
                }

                DgStudentScores.ItemsSource = null;
                DgStudentScores.ItemsSource = _students;
            }
            catch { }
        }

        private int[]? GetAnswerKey(string subjectCode, int testSet, int totalQuestions)
        {
            int[] answers = new int[totalQuestions];
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = "SELECT Answers FROM AnswerKeys WHERE SubjectCode = @code AND TestSet = @set";
                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@code", subjectCode);
                command.Parameters.AddWithValue("@set", testSet);
                var result = command.ExecuteScalar();

                if (result != null && !string.IsNullOrEmpty(result.ToString()))
                {
                    string[] parts = result.ToString()!.Split(',');
                    for (int i = 0; i < totalQuestions && i < parts.Length; i++)
                    {
                        int.TryParse(parts[i], out answers[i]);
                    }
                    return answers;
                }
            }
            catch { }
            return null;
        }

        private void BtnModeImage_Click(object sender, RoutedEventArgs e)
        {
            StopWebcam();

            PanelMobileServer.Visibility = Visibility.Collapsed;
            PreviewScrollViewer.Visibility = Visibility.Visible;
            PanelZoomControls.Visibility = Visibility.Visible;
            TxtPreviewStatus.Visibility = Visibility.Collapsed;

            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try { AnalyzeAnswerSheet(openFileDialog.FileName); }
                catch (Exception ex) { MessageBox.Show("เกิดข้อผิดพลาดในการประมวลผลภาพ: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
            else
            {
                TxtPreviewStatus.Visibility = Visibility.Visible;
                TxtPreviewStatus.Text = "ยกเลิกการเลือกไฟล์...";
            }
        }

        private static OpenCvSharp.Point2f[] OrderPoints(OpenCvSharp.Point[] pts)
        {
            var ordered = new OpenCvSharp.Point2f[4];
            var sum = new double[4];
            var diff = new double[4];
            for (int i = 0; i < 4; i++) { sum[i] = pts[i].X + pts[i].Y; diff[i] = pts[i].X - pts[i].Y; }
            ordered[0] = new OpenCvSharp.Point2f(pts[Array.IndexOf(sum, sum.Min())].X, pts[Array.IndexOf(sum, sum.Min())].Y);
            ordered[2] = new OpenCvSharp.Point2f(pts[Array.IndexOf(sum, sum.Max())].X, pts[Array.IndexOf(sum, sum.Max())].Y);
            ordered[1] = new OpenCvSharp.Point2f(pts[Array.IndexOf(diff, diff.Max())].X, pts[Array.IndexOf(diff, diff.Max())].Y);
            ordered[3] = new OpenCvSharp.Point2f(pts[Array.IndexOf(diff, diff.Min())].X, pts[Array.IndexOf(diff, diff.Min())].Y);
            return ordered;
        }

        private static Mat WarpBox(Mat src, OpenCvSharp.Point[] contour, int width, int height)
        {
            var orderedPts = OrderPoints(contour);
            var dstPts = new[]
            {
                new OpenCvSharp.Point2f(0, 0),
                new OpenCvSharp.Point2f(width - 1, 0),
                new OpenCvSharp.Point2f(width - 1, height - 1),
                new OpenCvSharp.Point2f(0, height - 1)
            };
            using Mat matrix = Cv2.GetPerspectiveTransform(orderedPts, dstPts);
            Mat warped = new Mat();
            Cv2.WarpPerspective(src, warped, matrix, new OpenCvSharp.Size(width, height));
            return warped;
        }

        /// <summary>
        /// แปลงภาพขาวดำสำหรับ OMR ด้วย Adaptive Threshold ร่วมกับ Otsu เพื่อทนต่อเงาและแสงที่ไม่สม่ำเสมอ
        /// </summary>
        private static Mat CreateOmrThreshold(Mat gray)
        {
            int blockSize = Math.Clamp((int)(gray.Width * 0.09) | 1, 31, 151);
            Mat adaptive = new Mat();
            Cv2.AdaptiveThreshold(gray, adaptive, 255, AdaptiveThresholdTypes.GaussianC, ThresholdTypes.BinaryInv, blockSize, 15);
            return adaptive;
        }

        private static bool TryBuildClampedRect(int x, int y, int w, int h, int maxW, int maxH, out OpenCvSharp.Rect rect)
        {
            if (x < 0) { w += x; x = 0; }
            if (y < 0) { h += y; y = 0; }
            if (x + w > maxW) w = maxW - x;
            if (y + h > maxH) h = maxH - y;
            if (w <= 0 || h <= 0)
            {
                rect = default;
                return false;
            }
            rect = new OpenCvSharp.Rect(x, y, w, h);
            return true;
        }

        private static int CountNonZeroInRoi(Mat binaryMat, OpenCvSharp.Rect roi)
        {
            using Mat sub = new Mat(binaryMat, roi);
            return Cv2.CountNonZero(sub);
        }

        private StudentScoreModel? MatchStudentByScannedId(string scannedId, out bool isAmbiguous)
        {
            isAmbiguous = false;
            if (_students == null || _students.Count == 0 || string.IsNullOrWhiteSpace(scannedId) || scannedId.Contains('?'))
            {
                return null;
            }

            // 1. ตรงกันทุกหลักแบบเป๊ะๆ (เช่น 66001 == 66001)
            var exact = _students.FirstOrDefault(s => string.Equals(s.StudentId, scannedId, StringComparison.Ordinal));
            if (exact != null) return exact;

            // 2. ตรงกันหลังตัดเลข 0 นำหน้า (เช่น สแกนได้ 01234 กับรหัส 1234)
            string trimmedScanned = scannedId.TrimStart('0');
            if (!string.IsNullOrEmpty(trimmedScanned))
            {
                var zeroNormalized = _students.Where(s =>
                    string.Equals((s.StudentId ?? string.Empty).TrimStart('0'), trimmedScanned, StringComparison.Ordinal)).ToList();
                if (zeroNormalized.Count == 1) return zeroNormalized[0];
                if (zeroNormalized.Count > 1) { isAmbiguous = true; return null; }
            }

            // 3. Fallback กรณีรหัสนักเรียนยาวกว่า 5 หลักและพิมพ์ 5 หลักท้ายลงบนกระดาษ (ยอมรับเฉพาะกรณีที่ไม่ซ้ำกัน)
            var suffixMatches = _students.Where(s =>
                s.StudentId != null && s.StudentId.Length > scannedId.Length && s.StudentId.EndsWith(scannedId, StringComparison.Ordinal)).ToList();
            if (suffixMatches.Count == 1) return suffixMatches[0];
            if (suffixMatches.Count > 1) { isAmbiguous = true; return null; }

            return null;
        }

        // ==========================================
        // ระบบประมวลผลภาพ OMR (สแกน 3 กรอบตาราง)
        // ==========================================
        private void AnalyzeAnswerSheet(string filePath)
        {
            using Mat imgOriginal = Cv2.ImRead(filePath);
            if (imgOriginal.Empty())
            {
                MessageBox.Show("ไม่สามารถเปิดไฟล์รูปภาพได้ ไฟล์อาจเสียหายหรือไม่ใช่รูปภาพที่รองรับ", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            AnalyzeAnswerSheetFromMat(imgOriginal);
        }

        private void AnalyzeAnswerSheetFromMat(Mat imgOriginal)
        {
            BtnZoomReset_Click(null, null);

            using Mat imgGray = new Mat();
            using Mat imgBlurred = new Mat();
            using Mat imgCanny = new Mat();
            using Mat kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(3, 3));

            Cv2.CvtColor(imgOriginal, imgGray, ColorConversionCodes.BGR2GRAY);
            Cv2.GaussianBlur(imgGray, imgBlurred, new OpenCvSharp.Size(5, 5), 0);
            Cv2.Canny(imgBlurred, imgCanny, 50, 150);
            Cv2.Dilate(imgCanny, imgCanny, kernel);

            Cv2.FindContours(imgCanny, out OpenCvSharp.Point[][] contours, out _, RetrievalModes.Tree, ContourApproximationModes.ApproxSimple);

            List<OpenCvSharp.Point[]> mainBoxes = new List<OpenCvSharp.Point[]>();
            double imgArea = (double)imgOriginal.Width * imgOriginal.Height;

            foreach (var contour in contours)
            {
                var approx = Cv2.ApproxPolyDP(contour, 0.02 * Cv2.ArcLength(contour, true), true);
                if (approx.Length == 4)
                {
                    var rect = Cv2.BoundingRect(approx);
                    double rectArea = (double)rect.Width * rect.Height;

                    if (rect.Width > imgOriginal.Width * 0.55 && rect.Height < imgOriginal.Height * 0.7 && rectArea > imgArea * 0.03)
                    {
                        bool isDuplicate = false;
                        foreach (var existing in mainBoxes)
                        {
                            var eRect = Cv2.BoundingRect(existing);
                            if (Math.Abs((rect.Y + rect.Height / 2) - (eRect.Y + eRect.Height / 2)) < 50)
                            {
                                isDuplicate = true;
                                break;
                            }
                        }
                        if (!isDuplicate) mainBoxes.Add(approx);
                    }
                }
            }

            if (mainBoxes.Count < 3)
            {
                MessageBox.Show($"พบกรอบข้อมูลเพียง {mainBoxes.Count} ส่วน (ต้องการ 3 ส่วน: หัวกระดาษ, คำแนะนำ, ข้อสอบ)\nกรุณาถ่ายภาพให้เห็นกรอบตารางชัดเจนทั้งหน้าครับ", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            mainBoxes = mainBoxes.OrderBy(b => b.Average(p => p.Y)).ToList();
            var headerBox = mainBoxes[0];
            var instrBox = mainBoxes[1];
            var questionBox = mainBoxes[2];

            // ================== 1. ส่วนหัวกระดาษ (รหัสนักเรียน 5 หลัก + ช่องขาดสอบ/ยกเลิก) ==================
            var hPts = OrderPoints(headerBox);
            float hMaxWidth = (float)Math.Max(
                Math.Sqrt(Math.Pow(hPts[1].X - hPts[0].X, 2) + Math.Pow(hPts[1].Y - hPts[0].Y, 2)),
                Math.Sqrt(Math.Pow(hPts[2].X - hPts[3].X, 2) + Math.Pow(hPts[2].Y - hPts[3].Y, 2)));
            float hMaxHeight = (float)Math.Max(
                Math.Sqrt(Math.Pow(hPts[3].X - hPts[0].X, 2) + Math.Pow(hPts[3].Y - hPts[0].Y, 2)),
                Math.Sqrt(Math.Pow(hPts[2].X - hPts[1].X, 2) + Math.Pow(hPts[2].Y - hPts[1].Y, 2)));

            using Mat headerWarped = WarpBox(imgOriginal, headerBox, Math.Max(10, (int)hMaxWidth), Math.Max(10, (int)hMaxHeight));
            using Mat headerGray = new Mat();
            Cv2.CvtColor(headerWarped, headerGray, ColorConversionCodes.BGR2GRAY);
            using Mat headerThresh = CreateOmrThreshold(headerGray);
            using Mat reviewHeader = new Mat();
            Cv2.CvtColor(headerWarped, reviewHeader, ColorConversionCodes.BGR2RGB);

            // ตรวจช่องกรรมการคุมสอบ: ขาดสอบ ("ข") และ ยกเลิก ("ย")
            bool isAbsentMarked = false;
            bool isCancelledMarked = false;
            int statusBoxW = Math.Max(8, (int)(hMaxWidth * 0.032f));
            int statusBoxH = Math.Max(8, (int)(hMaxHeight * 0.075f));
            int statusCenterX = (int)(hMaxWidth * 0.094f);
            if (TryBuildClampedRect(statusCenterX - statusBoxW / 2, (int)(hMaxHeight * 0.51f) - statusBoxH / 2, statusBoxW, statusBoxH, headerThresh.Width, headerThresh.Height, out var absentRoi))
            {
                int px = CountNonZeroInRoi(headerThresh, absentRoi);
                isAbsentMarked = px > (absentRoi.Width * absentRoi.Height * 0.35);
                Cv2.Rectangle(reviewHeader, absentRoi, isAbsentMarked ? new Scalar(255, 140, 0) : new Scalar(150, 150, 255), isAbsentMarked ? 2 : 1);
            }
            if (TryBuildClampedRect(statusCenterX - statusBoxW / 2, (int)(hMaxHeight * 0.86f) - statusBoxH / 2, statusBoxW, statusBoxH, headerThresh.Width, headerThresh.Height, out var cancelRoi))
            {
                int px = CountNonZeroInRoi(headerThresh, cancelRoi);
                isCancelledMarked = px > (cancelRoi.Width * cancelRoi.Height * 0.35);
                Cv2.Rectangle(reviewHeader, cancelRoi, isCancelledMarked ? new Scalar(255, 0, 0) : new Scalar(150, 150, 255), isCancelledMarked ? 2 : 1);
            }

            float idGridStartX = hMaxWidth * 0.729f;
            float idGridWidth = hMaxWidth * 0.271f;
            float colWidth = idGridWidth / 5.0f;
            float idRowHeight = hMaxHeight / 12.0f;

            StringBuilder scannedIdBuilder = new StringBuilder();
            for (int c = 0; c < 5; c++)
            {
                int maxPixels = 0;
                int selectedDigit = -1;
                int markedDigitsInCol = 0;

                for (int r = 0; r < 10; r++)
                {
                    float xCenter = idGridStartX + (c * colWidth) + (colWidth / 2.0f);
                    float yCenter = (r + 2) * idRowHeight + (idRowHeight / 2.0f);
                    int bWidth = (int)(colWidth * 0.6f);
                    int bHeight = (int)(idRowHeight * 0.8f);
                    int x = (int)(xCenter - (bWidth / 2.0f));
                    int y = (int)(yCenter - (bHeight / 2.0f));

                    if (!TryBuildClampedRect(x, y, bWidth, bHeight, headerThresh.Width, headerThresh.Height, out var roi)) continue;

                    int whitePx = CountNonZeroInRoi(headerThresh, roi);
                    Cv2.Rectangle(reviewHeader, roi, new Scalar(255, 0, 0), 1);

                    if (whitePx > (roi.Width * roi.Height * 0.30))
                    {
                        markedDigitsInCol++;
                        if (whitePx > maxPixels)
                        {
                            maxPixels = whitePx;
                            selectedDigit = r;
                        }
                    }
                }

                if (markedDigitsInCol == 1 && selectedDigit != -1)
                {
                    scannedIdBuilder.Append(selectedDigit);
                    float xCenter = idGridStartX + (c * colWidth) + (colWidth / 2.0f);
                    float yCenter = (selectedDigit + 2) * idRowHeight + (idRowHeight / 2.0f);
                    int bWidth = (int)(colWidth * 0.6f);
                    int bHeight = (int)(idRowHeight * 0.8f);
                    if (TryBuildClampedRect((int)(xCenter - bWidth / 2.0f), (int)(yCenter - bHeight / 2.0f), bWidth, bHeight, headerThresh.Width, headerThresh.Height, out var hitRoi))
                    {
                        Cv2.Rectangle(reviewHeader, hitRoi, new Scalar(0, 255, 0), 2);
                    }
                }
                else
                {
                    scannedIdBuilder.Append('?');
                }
            }

            string finalStudentId = scannedIdBuilder.ToString();
            var matchedStudent = MatchStudentByScannedId(finalStudentId, out bool isAmbiguousStudent);
            string studentNameDisplay = isAmbiguousStudent
                ? "พบนักเรียนมากกว่า 1 คนที่รหัสซ้ำกัน (กรุณาตรวจสอบ)"
                : (matchedStudent != null ? $"{matchedStudent.StudentName} (รหัส: {matchedStudent.StudentId})" : "ไม่พบชื่อในระบบ (กรุณาเช็ครหัสนักเรียน)");

            bool allowUpdate = true;
            if (isCancelledMarked)
            {
                allowUpdate = false;
            }
            else if (matchedStudent != null && matchedStudent.IsGraded)
            {
                var result = MessageBox.Show(
                    $"รหัสนักเรียน {matchedStudent.StudentId} ({matchedStudent.StudentName})\nมีคะแนนถูกบันทึกไว้แล้ว ({matchedStudent.Score} คะแนน)\n\nคุณต้องการตรวจและบันทึกคะแนนทับใหม่หรือไม่?",
                    "พบข้อมูลซ้ำ", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (result == MessageBoxResult.No) allowUpdate = false;
            }

            // ================== 2. ส่วนคำแนะนำ (รหัสชุดข้อสอบ 1-6) ==================
            var iPts = OrderPoints(instrBox);
            float iMaxWidth = (float)Math.Max(
                Math.Sqrt(Math.Pow(iPts[1].X - iPts[0].X, 2) + Math.Pow(iPts[1].Y - iPts[0].Y, 2)),
                Math.Sqrt(Math.Pow(iPts[2].X - iPts[3].X, 2) + Math.Pow(iPts[2].Y - iPts[3].Y, 2)));
            float iMaxHeight = (float)Math.Max(
                Math.Sqrt(Math.Pow(iPts[3].X - iPts[0].X, 2) + Math.Pow(iPts[3].Y - iPts[0].Y, 2)),
                Math.Sqrt(Math.Pow(iPts[2].X - iPts[1].X, 2) + Math.Pow(iPts[2].Y - iPts[1].Y, 2)));

            using Mat instrWarped = WarpBox(imgOriginal, instrBox, Math.Max(10, (int)iMaxWidth), Math.Max(10, (int)iMaxHeight));
            using Mat instrGray = new Mat();
            Cv2.CvtColor(instrWarped, instrGray, ColorConversionCodes.BGR2GRAY);
            using Mat instrThresh = CreateOmrThreshold(instrGray);
            using Mat reviewInstr = new Mat();
            Cv2.CvtColor(instrWarped, reviewInstr, ColorConversionCodes.BGR2RGB);

            var markedSets = new List<int>();
            float setStartX = iMaxWidth * 0.328f;
            float setGap = iMaxWidth * 0.104f;
            float setY = iMaxHeight * 0.892f;
            float setBoxSize = iMaxHeight * 0.166f;

            for (int i = 0; i < 6; i++)
            {
                if (!TryBuildClampedRect((int)(setStartX + (i * setGap) - (setBoxSize / 2)), (int)(setY - (setBoxSize / 2)), (int)setBoxSize, (int)setBoxSize, instrThresh.Width, instrThresh.Height, out var roi)) continue;

                int whitePx = CountNonZeroInRoi(instrThresh, roi);
                Cv2.Rectangle(reviewInstr, roi, new Scalar(255, 0, 0), 1);
                if (whitePx > (roi.Width * roi.Height * 0.25))
                {
                    markedSets.Add(i + 1);
                }
            }

            int scannedSet = markedSets.Count == 1 ? markedSets[0] : -1;
            if (scannedSet != -1 &&
                TryBuildClampedRect((int)(setStartX + ((scannedSet - 1) * setGap) - (setBoxSize / 2)), (int)(setY - (setBoxSize / 2)), (int)setBoxSize, (int)setBoxSize, instrThresh.Width, instrThresh.Height, out var hitSetRoi))
            {
                Cv2.Rectangle(reviewInstr, hitSetRoi, new Scalar(0, 255, 0), 2);
            }

            // ================== 3. ส่วนช่องฝนคำตอบ (รองรับตรวจจับฝนซ้ำ) ==================
            var qPts = OrderPoints(questionBox);
            float qMaxWidth = (float)Math.Max(
                Math.Sqrt(Math.Pow(qPts[1].X - qPts[0].X, 2) + Math.Pow(qPts[1].Y - qPts[0].Y, 2)),
                Math.Sqrt(Math.Pow(qPts[2].X - qPts[3].X, 2) + Math.Pow(qPts[2].Y - qPts[3].Y, 2)));
            float qMaxHeight = (float)Math.Max(
                Math.Sqrt(Math.Pow(qPts[3].X - qPts[0].X, 2) + Math.Pow(qPts[3].Y - qPts[0].Y, 2)),
                Math.Sqrt(Math.Pow(qPts[2].X - qPts[1].X, 2) + Math.Pow(qPts[2].Y - qPts[1].Y, 2)));

            using Mat qWarped = WarpBox(imgOriginal, questionBox, Math.Max(10, (int)qMaxWidth), Math.Max(10, (int)qMaxHeight));
            using Mat qGray = new Mat();
            Cv2.CvtColor(qWarped, qGray, ColorConversionCodes.BGR2GRAY);
            using Mat qThresh = CreateOmrThreshold(qGray);
            using Mat reviewQuestions = new Mat();
            Cv2.CvtColor(qWarped, reviewQuestions, ColorConversionCodes.BGR2RGB);

            int totalQuestions = _currentSubject != null && _currentSubject.TotalQuestions > 0
                ? Math.Min(_currentSubject.TotalQuestions, 100)
                : 50;
            int sheetQuestions = GetSelectedSheetQuestions(totalQuestions);
            int[] studentAnswers = new int[totalQuestions];
            int doubleMarkedCount = 0;

            int itemsPerCol = 25;
            int totalCols = Math.Max(1, (int)Math.Ceiling((double)sheetQuestions / itemsPerCol));

            float topMargin = qMaxHeight * 0.042f;
            float bottomMargin = qMaxHeight * 0.005f;
            float rowHeight = (qMaxHeight - topMargin - bottomMargin) / 25.0f;
            float bubbleWidth = qMaxWidth * 0.038f;
            float bubbleGap = qMaxWidth * 0.040f;

            for (int q = 0; q < totalQuestions; q++)
            {
                int col = q / itemsPerCol;
                int row = q % itemsPerCol;
                float startX = totalCols switch
                {
                    4 => col switch { 0 => qMaxWidth * 0.065f, 1 => qMaxWidth * 0.308f, 2 => qMaxWidth * 0.550f, _ => qMaxWidth * 0.793f },
                    3 => col switch { 0 => qMaxWidth * 0.065f, 1 => qMaxWidth * 0.388f, _ => qMaxWidth * 0.711f },
                    2 => col == 0 ? qMaxWidth * 0.065f : qMaxWidth * 0.550f,
                    _ => qMaxWidth * 0.065f
                };

                int startY = (int)(topMargin + (row * rowHeight));
                int bWidth = (int)bubbleWidth;
                int rHeight = (int)rowHeight;

                var markedChoices = new List<(int Choice, OpenCvSharp.Rect Roi)>();

                for (int c = 0; c < 4; c++)
                {
                    int x = (int)(startX + (c * bubbleGap));
                    if (!TryBuildClampedRect(x, startY, bWidth, rHeight, qThresh.Width, qThresh.Height, out var roiRect)) continue;

                    int whitePixels = CountNonZeroInRoi(qThresh, roiRect);
                    Cv2.Rectangle(reviewQuestions, roiRect, new Scalar(255, 0, 0), 1);

                    int minRequiredPixels = Math.Max(40, (int)(roiRect.Width * roiRect.Height * 0.28));
                    if (whitePixels > minRequiredPixels)
                    {
                        markedChoices.Add((c + 1, roiRect));
                    }
                }

                if (markedChoices.Count == 1)
                {
                    studentAnswers[q] = markedChoices[0].Choice;
                    Cv2.Rectangle(reviewQuestions, markedChoices[0].Roi, new Scalar(0, 255, 0), 2);
                }
                else if (markedChoices.Count > 1)
                {
                    // ฝนเกิน 1 ตัวเลือก -> โมฆะ (0 คะแนน) และตีกรอบสีส้มแจ้งเตือน
                    studentAnswers[q] = -2;
                    doubleMarkedCount++;
                    foreach (var item in markedChoices)
                    {
                        Cv2.Rectangle(reviewQuestions, item.Roi, new Scalar(255, 165, 0), 2);
                    }
                }
                else
                {
                    studentAnswers[q] = -1;
                }
            }

            int score = 0;
            bool gradingSuccess = false;
            string gradingMsg = string.Empty;

            if (isCancelledMarked)
            {
                gradingMsg = "\n[ยกเลิก] กระดาษคำตอบแผ่นนี้ถูกระบายช่อง 'ยกเลิกกระดาษแผ่นนี้' (ข้ามการบันทึกคะแนน)";
            }
            else if (markedSets.Count > 1)
            {
                gradingMsg = "\n[คำเตือน] พบการฝนรหัสชุดข้อสอบมากกว่า 1 ชุด ไม่สามารถระบุเฉลยได้";
            }
            else if (scannedSet != -1 && _currentSubject != null)
            {
                int[]? answerKey = GetAnswerKey(_currentSubject.SubjectCode, scannedSet, totalQuestions);
                if (answerKey != null)
                {
                    for (int q = 0; q < totalQuestions; q++)
                    {
                        if (studentAnswers[q] > 0 && studentAnswers[q] == answerKey[q]) score++;
                    }
                    gradingSuccess = true;

                    if (matchedStudent != null && allowUpdate)
                    {
                        matchedStudent.Score = score;
                        matchedStudent.IsGraded = true;
                        DgStudentScores.Items.Refresh();
                    }
                }
                else
                {
                    gradingMsg = $"\n[คำเตือน] ยังไม่ได้บันทึกเฉลย 'ชุดที่ {scannedSet}' ไว้ในฐานข้อมูล";
                }
            }
            else
            {
                gradingMsg = "\n[คำเตือน] ไม่สามารถตรวจข้อสอบได้เนื่องจาก 'รหัสชุดข้อสอบ' ไม่ถูกระบุ";
            }

            int targetW = reviewQuestions.Width;
            using Mat resizedHeader = new Mat();
            using Mat resizedInstr = new Mat();
            Cv2.Resize(reviewHeader, resizedHeader, new OpenCvSharp.Size(targetW, Math.Max(1, (int)(reviewHeader.Height * ((double)targetW / reviewHeader.Width)))));
            Cv2.Resize(reviewInstr, resizedInstr, new OpenCvSharp.Size(targetW, Math.Max(1, (int)(reviewInstr.Height * ((double)targetW / reviewInstr.Width)))));

            using Mat finalReview = new Mat();
            Cv2.VConcat(new[] { resizedHeader, resizedInstr, reviewQuestions }, finalReview);

            ImgPreview.Source = finalReview.ToWriteableBitmap();

            TxtPreviewStatus.Visibility = Visibility.Visible;
            TxtPreviewStatus.Text = "ประมวลผลสำเร็จ สามารถเลื่อนและซูมดูภาพได้";

            string finalMsg = $"ผลการสแกนกระดาษคำตอบ\n\n" +
                              $"รหัสนักเรียน (สแกนได้): {finalStudentId}\n" +
                              $"ชื่อ-นามสกุล: {studentNameDisplay}\n" +
                              $"ชุดข้อสอบ: {(scannedSet != -1 ? scannedSet.ToString() : (markedSets.Count > 1 ? "ฝนซ้ำหลายชุด" : "ไม่พบการฝน"))}\n" +
                              $"จำนวนข้อสอบ: {totalQuestions} ข้อ";

            if (doubleMarkedCount > 0)
            {
                finalMsg += $"\n[คำเตือน] พบการฝนหลายตัวเลือกในข้อเดียวกัน: {doubleMarkedCount} ข้อ (นับ 0 คะแนน)";
            }

            if (isAbsentMarked)
            {
                finalMsg += "\n[คำเตือน] ตรวจพบการระบายช่อง 'กรณีขาดสอบ'";
            }

            finalMsg += "\n\n";

            if (gradingSuccess)
            {
                if (!allowUpdate && matchedStudent != null)
                {
                    finalMsg += $"ข้ามการอัปเดตคะแนน (ยังคงใช้คะแนนเดิม: {matchedStudent.Score})";
                }
                else
                {
                    finalMsg += $"คะแนนที่ได้: {score} / {totalQuestions} คะแนน";
                }
            }
            else
            {
                finalMsg += gradingMsg;
            }

            MessageBox.Show(finalMsg, "OMR Engine - StudentTest");
        }

        // ==========================================
        // ระบบพิมพ์รายงานสรุปผลคะแนน
        // ==========================================
        private void BtnPrintScores_Click(object sender, RoutedEventArgs e)
        {
            if (_currentSubject == null || _students == null || _students.Count == 0)
            {
                MessageBox.Show("ไม่มีข้อมูลนักเรียนให้พิมพ์รายงาน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ScoreReportWindow reportWindow = new ScoreReportWindow(
                _students,
                _currentSubject,
                _dbPath,
                _schoolName,
                _schoolLogo,
                _teacherName)
            {
                Owner = this
            };
            reportWindow.ShowDialog();
        }

        private void BtnExportToAdmin_Click(object sender, RoutedEventArgs e)
        {
            if (_currentSubject == null) return;

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    SchoolDatabaseService.EnsureSchema(connection);

                    int projectId = _currentSubject.ProjectId;
                    if (projectId == 0)
                    {
                        using var projCmd = new SqliteCommand("SELECT ProjectId FROM ExamSubjects WHERE SubjectCode = @code LIMIT 1", connection);
                        projCmd.Parameters.AddWithValue("@code", _currentSubject.SubjectCode);
                        object? res = projCmd.ExecuteScalar();
                        if (res != null && res != DBNull.Value)
                        {
                            projectId = Convert.ToInt32(res);
                        }
                    }

                    using var transaction = connection.BeginTransaction();

                    using (var delCmd = new SqliteCommand(
                        "DELETE FROM ExamResults WHERE SubjectCode = @code AND (ProjectId = @projectId OR ProjectId = 0)",
                        connection, transaction))
                    {
                        delCmd.Parameters.AddWithValue("@code", _currentSubject.SubjectCode);
                        delCmd.Parameters.AddWithValue("@projectId", projectId);
                        delCmd.ExecuteNonQuery();
                    }

                    string insertQuery = "INSERT INTO ExamResults (ProjectId, SubjectCode, StudentId, Score, ImportedDate) VALUES (@projectId, @code, @studentId, @score, CURRENT_TIMESTAMP)";
                    foreach (var student in _students.Where(s => s.IsGraded))
                    {
                        using var cmd = new SqliteCommand(insertQuery, connection, transaction);
                        cmd.Parameters.AddWithValue("@projectId", projectId);
                        cmd.Parameters.AddWithValue("@code", _currentSubject.SubjectCode);
                        cmd.Parameters.AddWithValue("@studentId", student.StudentId);
                        cmd.Parameters.AddWithValue("@score", student.Score);
                        cmd.ExecuteNonQuery();
                    }

                    transaction.Commit();
                }

                MessageBox.Show("บันทึกผลคะแนนเรียบร้อยแล้ว!\nสามารถส่งไฟล์ .STDB นี้กลับให้ฝ่ายวิชาการนำเข้าคะแนนได้เลยครับ", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาด: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
