using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using QRCoder;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using System.Windows.Media;

namespace StudentTest.Views
{
    // 🌟 โมเดลเก็บคะแนน พร้อมสถานะการตรวจ
    public class StudentScoreModel
    {
        public string StudentId { get; set; }
        public string StudentName { get; set; }
        public string Level { get; set; }
        public double Score { get; set; }
        public bool IsGraded { get; set; }
        public string DisplayScore => IsGraded ? Score.ToString() : "-";
    }

    public partial class TeacherGradingWindow : System.Windows.Window
    {
        private string _dbPath;
        private TeacherSubjectModel _initialSubject;
        private TeacherSubjectModel _currentSubject;
        private List<StudentScoreModel> _students;

        private System.Windows.Point? _lastDragPoint;

        private HttpListener _httpListener;
        private bool _isMobileServerRunning = false;
        private string _serverUrl = "";

        // 🌟 ตัวแปรเก็บข้อมูลโรงเรียนและครู เพื่อส่งต่อให้หน้าพิมพ์รายงาน
        private string _schoolName;
        private ImageSource _schoolLogo;
        private string _teacherName;

        public TeacherGradingWindow(string dbPath, TeacherSubjectModel subject, string schoolName = "โรงเรียนทดสอบระบบ", ImageSource schoolLogo = null, string teacherName = "ไม่ระบุ")
        {
            InitializeComponent();
            _dbPath = dbPath;
            _initialSubject = subject;

            // เก็บค่าไว้ใช้ตอนส่งไปหน้าปริ้นท์คะแนน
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
            if (_currentSubject != null && _students == null) LoadStudents();
        }

        protected override void OnClosed(EventArgs e)
        {
            StopMobileServer();
            base.OnClosed(e);
        }

        // ==========================================
        // 📱 ระบบ Mobile Web Server & ทะลวง Firewall
        // ==========================================
        private void BtnModeMobile_Click(object sender, RoutedEventArgs e)
        {
            ImgPreview.Visibility = Visibility.Collapsed;
            TxtPreviewStatus.Visibility = Visibility.Collapsed;
            PanelMobileServer.Visibility = Visibility.Visible;

            if (!_isMobileServerRunning)
            {
                StartMobileServer();
            }
        }

        private string GetLocalIPAddress()
        {
            try
            {
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    socket.Connect("8.8.8.8", 65530);
                    IPEndPoint endPoint = socket.LocalEndPoint as IPEndPoint;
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
                return "localhost";
            }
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
                try
                {
                    string batPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FixOMRFirewall.bat");
                    string batContent = "@echo off\n" +
                                        "echo ==========================================\n" +
                                        "echo SIBSIB OMR - Network & Firewall Setup\n" +
                                        "echo ==========================================\n" +
                                        "echo.\n" +
                                        "echo 1. Opening Firewall Port 8090...\n" +
                                        $"netsh advfirewall firewall add rule name=\"SIBSIB_OMR_Mobile_Port\" dir=in action=allow protocol=TCP localport={port}\n" +
                                        "echo.\n" +
                                        "echo 2. Granting HTTP Server Permissions...\n" +
                                        $"netsh http add urlacl url={listenPrefix} user=\"BUILTIN\\Users\"\n" +
                                        "echo.\n" +
                                        "echo Done! Press any key to close this window.\n" +
                                        "pause";

                    System.IO.File.WriteAllText(batPath, batContent, System.Text.Encoding.GetEncoding(874));

                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = batPath,
                        Verb = "runas",
                        UseShellExecute = true,
                        CreateNoWindow = false
                    };

                    var process = Process.Start(psi);
                    process?.WaitForExit();
                    try { System.IO.File.Delete(batPath); } catch { }

                    MessageBox.Show("ตั้งค่าเครือข่ายเรียบร้อยแล้ว!\nลองสแกน QR Code จากมือถือใหม่อีกครั้งครับ", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                    if (!_isMobileServerRunning) StartMobileServer();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"คุณปฏิเสธการให้สิทธิ์ หรือเกิดข้อผิดพลาด\n{ex.Message}", "ล้มเหลว", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void StopMobileServer()
        {
            _isMobileServerRunning = false;
            if (_httpListener != null)
            {
                try { _httpListener.Stop(); _httpListener.Close(); } catch { }
            }
        }

        private void GenerateQRCode(string url)
        {
            try
            {
                QRCodeGenerator qrGenerator = new QRCodeGenerator();
                QRCodeData qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
                QRCode qrCode = new QRCode(qrCodeData);
                System.Drawing.Bitmap qrBitmap = qrCode.GetGraphic(20);

                using (MemoryStream memory = new MemoryStream())
                {
                    qrBitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                    memory.Position = 0;
                    BitmapImage bitmapImage = new BitmapImage();
                    bitmapImage.BeginInit();
                    bitmapImage.StreamSource = memory;
                    bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                    bitmapImage.EndInit();
                    ImgQrCode.Source = bitmapImage;
                }
            }
            catch { }
        }

        private async Task ListenForMobileRequests()
        {
            while (_isMobileServerRunning)
            {
                try
                {
                    HttpListenerContext context = await _httpListener.GetContextAsync();
                    HttpListenerRequest request = context.Request;
                    HttpListenerResponse response = context.Response;

                    if (request.HttpMethod == "GET")
                    {
                        string html = GetMobileHtmlPage();
                        byte[] buffer = System.Text.Encoding.UTF8.GetBytes(html);
                        response.ContentType = "text/html; charset=utf-8";
                        response.ContentLength64 = buffer.Length;
                        await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                        response.OutputStream.Close();
                    }
                    else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/upload")
                    {
                        using (var reader = new StreamReader(request.InputStream))
                        {
                            string base64Data = await reader.ReadToEndAsync();
                            var parts = base64Data.Split(',');
                            if (parts.Length > 1)
                            {
                                byte[] imgBytes = Convert.FromBase64String(parts[1]);
                                string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"scan_{DateTime.Now.Ticks}.jpg");
                                File.WriteAllBytes(tempPath, imgBytes);

                                Application.Current.Dispatcher.Invoke(() =>
                                {
                                    PanelMobileServer.Visibility = Visibility.Collapsed;
                                    ImgPreview.Visibility = Visibility.Visible;
                                    TxtPreviewStatus.Visibility = Visibility.Visible;
                                    TxtPreviewStatus.Text = "กำลังวิเคราะห์ภาพ...";

                                    try
                                    {
                                        AnalyzeAnswerSheet(tempPath);
                                    }
                                    catch (Exception ex)
                                    {
                                        MessageBox.Show("อ่านภาพล้มเหลว: " + ex.Message);
                                    }
                                });
                            }
                        }

                        byte[] resBuffer = System.Text.Encoding.UTF8.GetBytes("SUCCESS");
                        await response.OutputStream.WriteAsync(resBuffer, 0, resBuffer.Length);
                        response.OutputStream.Close();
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

        private string GetMobileHtmlPage()
        {
            return @"
            <!DOCTYPE html>
            <html lang='th'>
            <head>
                <meta charset='UTF-8'>
                <meta name='viewport' content='width=device-width, initial-scale=1.0'>
                <title>สแกนข้อสอบ</title>
                <style>
                    body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; text-align: center; background: #ECF0F1; padding: 20px; color: #2C3E50; }
                    .card { background: white; padding: 20px; border-radius: 15px; box-shadow: 0 4px 6px rgba(0,0,0,0.1); }
                    .btn { background: #27AE60; color: white; padding: 15px 30px; font-size: 18px; font-weight: bold; border: none; border-radius: 10px; width: 100%; margin-top: 20px; cursor: pointer; }
                    .upload-btn { background: #2980B9; margin-top: 15px; }
                    #preview { max-width: 100%; margin-top: 20px; border-radius: 10px; display: none; border: 2px dashed #BDC3C7; }
                </style>
            </head>
            <body>
                <div class='card'>
                    <h2 style='margin-top:0;'>📷 SIBSIB Scanner</h2>
                    <p style='color: #7F8C8D;'>ถ่ายรูปกระดาษคำตอบให้เห็นกรอบตารางชัดเจนทั้งหน้า</p>
                    
                    <input type='file' id='cameraInput' accept='image/*' capture='environment' style='display:none;'>
                    <button class='btn' onclick=""document.getElementById('cameraInput').click()"">📸 เปิดกล้องถ่ายภาพ</button>
                    
                    <img id='preview' />
                    <button class='btn upload-btn' id='btnSend' style='display:none;' onclick='uploadImage()'>📤 ส่งเข้าคอมพิวเตอร์</button>
                </div>

                <script>
                    let fileToUpload = null;
                    document.getElementById('cameraInput').addEventListener('change', function(e) {
                        if(e.target.files.length > 0) {
                            fileToUpload = e.target.files[0];
                            document.getElementById('preview').src = URL.createObjectURL(fileToUpload);
                            document.getElementById('preview').style.display = 'block';
                            document.getElementById('btnSend').style.display = 'block';
                        }
                    });

                    function uploadImage() {
                        if(!fileToUpload) return;
                        let btn = document.getElementById('btnSend');
                        btn.innerText = '⏳ กำลังส่งข้อมูล...';
                        btn.style.background = '#F39C12';
                        btn.disabled = true;

                        let reader = new FileReader();
                        reader.readAsDataURL(fileToUpload);
                        reader.onload = function() {
                            fetch('/upload', {
                                method: 'POST',
                                body: reader.result
                            }).then(res => {
                                btn.innerText = '✅ ส่งรูปภาพสำเร็จ!';
                                btn.style.background = '#27AE60';
                                setTimeout(() => { 
                                    btn.innerText = '📤 ส่งภาพต่อไป'; 
                                    btn.style.background = '#2980B9';
                                    btn.disabled = false; 
                                }, 2000);
                            }).catch(err => {
                                alert('การส่งข้อมูลล้มเหลว โปรดเช็คการเชื่อมต่อเครือข่าย WiFi');
                                btn.innerText = '📤 ลองส่งใหม่อีกครั้ง'; 
                                btn.style.background = '#E74C3C';
                                btn.disabled = false;
                            });
                        };
                    }
                </script>
            </body>
            </html>";
        }

        // ==========================================
        // 🔍 ระบบควบคุมการ Zoom & Pan 
        // ==========================================
        private void BtnZoomIn_Click(object sender, RoutedEventArgs e) { if (ImgScale != null) { ImgScale.ScaleX += 0.2; ImgScale.ScaleY += 0.2; } }
        private void BtnZoomOut_Click(object sender, RoutedEventArgs e) { if (ImgScale != null && ImgScale.ScaleX > 0.4) { ImgScale.ScaleX -= 0.2; ImgScale.ScaleY -= 0.2; } }
        private void BtnZoomReset_Click(object sender, RoutedEventArgs e) { if (ImgScale != null && PreviewScrollViewer != null) { ImgScale.ScaleX = 1.0; ImgScale.ScaleY = 1.0; PreviewScrollViewer.ScrollToHorizontalOffset(0); PreviewScrollViewer.ScrollToVerticalOffset(0); } }
        private void PreviewScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e) { if (Keyboard.Modifiers == ModifierKeys.Control) { if (e.Delta > 0) BtnZoomIn_Click(null, null); else BtnZoomOut_Click(null, null); e.Handled = true; } }
        private void PreviewScrollViewer_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (ImgPreview.Source != null) { var scrollViewer = sender as ScrollViewer; _lastDragPoint = e.GetPosition(scrollViewer); scrollViewer.CaptureMouse(); scrollViewer.Cursor = Cursors.SizeAll; } }
        private void PreviewScrollViewer_PreviewMouseMove(object sender, MouseEventArgs e) { var scrollViewer = sender as ScrollViewer; if (_lastDragPoint.HasValue && scrollViewer.IsMouseCaptured) { System.Windows.Point posNow = e.GetPosition(scrollViewer); double dX = posNow.X - _lastDragPoint.Value.X; double dY = posNow.Y - _lastDragPoint.Value.Y; scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - dX); scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - dY); _lastDragPoint = posNow; } }
        private void PreviewScrollViewer_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) { var scrollViewer = sender as ScrollViewer; scrollViewer.ReleaseMouseCapture(); _lastDragPoint = null; scrollViewer.Cursor = Cursors.Hand; }

        private void LoadAllSubjects()
        {
            List<TeacherSubjectModel> subjects = new List<TeacherSubjectModel>();
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT * FROM Subjects";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                subjects.Add(new TeacherSubjectModel
                                {
                                    SubjectCode = reader["SubjectCode"].ToString(),
                                    SubjectName = reader["SubjectName"].ToString(),
                                    ClassLevel = reader["ClassLevel"].ToString(),
                                    TotalQuestions = reader["TotalQuestions"] != DBNull.Value ? Convert.ToInt32(reader["TotalQuestions"]) : 0
                                });
                            }
                        }
                    }
                }
            }
            catch { }

            if (subjects.Count == 0 && _initialSubject != null) subjects.Add(_initialSubject);
            CmbSubjects.ItemsSource = subjects;

            if (_initialSubject != null)
            {
                foreach (var sub in subjects)
                {
                    if (sub.SubjectCode == _initialSubject.SubjectCode)
                    {
                        CmbSubjects.SelectedItem = sub;
                        break;
                    }
                }
                if (CmbSubjects.SelectedItem == null && subjects.Count > 0) CmbSubjects.SelectedIndex = 0;
            }
        }

        private void CmbSubjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbSubjects.SelectedItem is TeacherSubjectModel selected)
            {
                _currentSubject = selected;
                TxtSubjectInfo.Text = $"วิชา: {_currentSubject.SubjectName} ({_currentSubject.SubjectCode}) ระดับชั้น {_currentSubject.ClassLevel}";
                LoadStudents();
            }
        }

        private void InitializeResultTable()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                string createTableQuery = @"
                    CREATE TABLE IF NOT EXISTS ExamResults (
                        ResultId INTEGER PRIMARY KEY AUTOINCREMENT,
                        SubjectCode TEXT NOT NULL,
                        StudentId TEXT NOT NULL,
                        Score REAL NOT NULL
                    )";
                using (var command = new SqliteCommand(createTableQuery, connection))
                {
                    command.ExecuteNonQuery();
                }
            }
        }

        // 🌟 โหลดรายชื่อพร้อมคะแนนเดิมที่เคยบันทึกไว้ขึ้นมาแสดงอัตโนมัติ
        private void LoadStudents()
        {
            _students = new List<StudentScoreModel>();
            if (_currentSubject == null) return;

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    // 1. โหลดรายชื่อนักเรียนทั้งหมดในระดับชั้นนี้
                    string query = "SELECT * FROM Students WHERE Level = @level";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@level", _currentSubject.ClassLevel);
                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string fullName = "";
                                try { fullName = $"{reader["FirstName"]} {reader["LastName"]}".Trim(); }
                                catch { try { fullName = reader["StudentName"].ToString(); } catch { fullName = "ไม่ระบุชื่อ"; } }

                                _students.Add(new StudentScoreModel
                                {
                                    StudentId = reader["StudentId"].ToString(),
                                    StudentName = fullName,
                                    Level = reader["Level"].ToString(),
                                    Score = 0,
                                    IsGraded = false
                                });
                            }
                        }
                    }

                    // 2. ดึงคะแนนเดิมที่เคยบันทึกไว้มาจับคู่
                    string scoreQuery = "SELECT StudentId, Score FROM ExamResults WHERE SubjectCode = @code";
                    using (var cmd2 = new SqliteCommand(scoreQuery, connection))
                    {
                        cmd2.Parameters.AddWithValue("@code", _currentSubject.SubjectCode);
                        using (var reader2 = cmd2.ExecuteReader())
                        {
                            while (reader2.Read())
                            {
                                string sId = reader2["StudentId"].ToString();
                                var stu = _students.FirstOrDefault(s => s.StudentId == sId);
                                if (stu != null)
                                {
                                    stu.Score = Convert.ToDouble(reader2["Score"]);
                                    stu.IsGraded = true;
                                }
                            }
                        }
                    }
                }
                DgStudentScores.ItemsSource = null;
                DgStudentScores.ItemsSource = _students;
            }
            catch { }
        }

        private int[] GetAnswerKey(string subjectCode, int testSet, int totalQuestions)
        {
            int[] answers = new int[totalQuestions];
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT Answers FROM AnswerKeys WHERE SubjectCode = @code AND TestSet = @set";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@code", subjectCode);
                        command.Parameters.AddWithValue("@set", testSet);
                        var result = command.ExecuteScalar();

                        if (result != null && !string.IsNullOrEmpty(result.ToString()))
                        {
                            string[] parts = result.ToString().Split(',');
                            for (int i = 0; i < totalQuestions && i < parts.Length; i++)
                            {
                                int.TryParse(parts[i], out answers[i]);
                            }
                            return answers;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private void BtnModeImage_Click(object sender, RoutedEventArgs e)
        {
            PanelMobileServer.Visibility = Visibility.Collapsed;
            ImgPreview.Visibility = Visibility.Visible;
            TxtPreviewStatus.Visibility = Visibility.Collapsed;

            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp";

            if (openFileDialog.ShowDialog() == true)
            {
                string imagePath = openFileDialog.FileName;
                try { AnalyzeAnswerSheet(imagePath); }
                catch (Exception ex) { MessageBox.Show("เกิดข้อผิดพลาดในการประมวลผลภาพ: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
            else
            {
                TxtPreviewStatus.Visibility = Visibility.Visible;
                TxtPreviewStatus.Text = "ยกเลิกการเลือกไฟล์...";
            }
        }

        private void BtnModeWebcam_Click(object sender, RoutedEventArgs e)
        {
            PanelMobileServer.Visibility = Visibility.Collapsed;
            ImgPreview.Visibility = Visibility.Visible;
            TxtPreviewStatus.Visibility = Visibility.Visible;
            TxtPreviewStatus.Text = "กำลังเปิดกล้อง Webcam... (เตรียมไว้สำหรับอัปเดตถัดไป)";
        }

        private OpenCvSharp.Point2f[] OrderPoints(OpenCvSharp.Point[] pts)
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

        private Mat WarpBox(Mat src, OpenCvSharp.Point[] contour, int width, int height)
        {
            var orderedPts = OrderPoints(contour);
            var dstPts = new OpenCvSharp.Point2f[] { new OpenCvSharp.Point2f(0, 0), new OpenCvSharp.Point2f(width - 1, 0), new OpenCvSharp.Point2f(width - 1, height - 1), new OpenCvSharp.Point2f(0, height - 1) };
            Mat matrix = Cv2.GetPerspectiveTransform(orderedPts, dstPts);
            Mat warped = new Mat();
            Cv2.WarpPerspective(src, warped, matrix, new OpenCvSharp.Size(width, height));
            return warped;
        }

        // ==========================================
        // 🧠 ระบบประมวลผลภาพ OMR (สแกน 3 กรอบตาราง)
        // ==========================================
        private void AnalyzeAnswerSheet(string filePath)
        {
            BtnZoomReset_Click(null, null);

            Mat imgOriginal = Cv2.ImRead(filePath);
            Mat imgGray = new Mat();
            Mat imgBlurred = new Mat();
            Mat imgCanny = new Mat();

            Cv2.CvtColor(imgOriginal, imgGray, ColorConversionCodes.BGR2GRAY);
            Cv2.GaussianBlur(imgGray, imgBlurred, new OpenCvSharp.Size(5, 5), 0);
            Cv2.Canny(imgBlurred, imgCanny, 50, 150);

            Mat kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(3, 3));
            Cv2.Dilate(imgCanny, imgCanny, kernel);

            OpenCvSharp.Point[][] contours;
            HierarchyIndex[] hierarchy;
            Cv2.FindContours(imgCanny, out contours, out hierarchy, RetrievalModes.Tree, ContourApproximationModes.ApproxSimple);

            List<OpenCvSharp.Point[]> mainBoxes = new List<OpenCvSharp.Point[]>();
            double imgArea = imgOriginal.Width * imgOriginal.Height;

            foreach (var contour in contours)
            {
                var approx = Cv2.ApproxPolyDP(contour, 0.02 * Cv2.ArcLength(contour, true), true);
                if (approx.Length == 4)
                {
                    var rect = Cv2.BoundingRect(approx);
                    double rectArea = rect.Width * rect.Height;

                    if (rect.Width > imgOriginal.Width * 0.55 && rect.Height < imgOriginal.Height * 0.7 && rectArea > imgArea * 0.03)
                    {
                        bool isDuplicate = false;
                        foreach (var existing in mainBoxes)
                        {
                            var eRect = Cv2.BoundingRect(existing);
                            if (Math.Abs((rect.Y + rect.Height / 2) - (eRect.Y + eRect.Height / 2)) < 50) { isDuplicate = true; break; }
                        }
                        if (!isDuplicate) mainBoxes.Add(approx);
                    }
                }
            }

            if (mainBoxes.Count >= 3)
            {
                mainBoxes = mainBoxes.OrderBy(b => b.Average(p => p.Y)).ToList();
                var headerBox = mainBoxes[0];
                var instrBox = mainBoxes[1];
                var questionBox = mainBoxes[2];

                var hPts = OrderPoints(headerBox);
                float hMaxWidth = (float)Math.Max(Math.Sqrt(Math.Pow(hPts[1].X - hPts[0].X, 2) + Math.Pow(hPts[1].Y - hPts[0].Y, 2)), Math.Sqrt(Math.Pow(hPts[2].X - hPts[3].X, 2) + Math.Pow(hPts[2].Y - hPts[3].Y, 2)));
                float hMaxHeight = (float)Math.Max(Math.Sqrt(Math.Pow(hPts[3].X - hPts[0].X, 2) + Math.Pow(hPts[3].Y - hPts[0].Y, 2)), Math.Sqrt(Math.Pow(hPts[2].X - hPts[1].X, 2) + Math.Pow(hPts[2].Y - hPts[1].Y, 2)));

                Mat headerWarped = WarpBox(imgOriginal, headerBox, (int)hMaxWidth, (int)hMaxHeight);
                Mat headerGray = new Mat(); Cv2.CvtColor(headerWarped, headerGray, ColorConversionCodes.BGR2GRAY);
                Mat headerThresh = new Mat(); Cv2.Threshold(headerGray, headerThresh, 150, 255, ThresholdTypes.BinaryInv);
                Mat reviewHeader = new Mat(); Cv2.CvtColor(headerWarped, reviewHeader, ColorConversionCodes.BGR2RGB);

                float idGridStartX = hMaxWidth * 0.729f;
                float idGridWidth = hMaxWidth * 0.271f;
                float colWidth = idGridWidth / 5.0f;
                float idRowHeight = hMaxHeight / 12.0f;

                string scannedId = "";
                for (int c = 0; c < 5; c++)
                {
                    int maxPixels = 0;
                    int selectedDigit = -1;
                    for (int r = 0; r < 10; r++)
                    {
                        float xCenter = idGridStartX + (c * colWidth) + (colWidth / 2.0f);
                        float yCenter = (r + 2) * idRowHeight + (idRowHeight / 2.0f);
                        int bWidth = (int)(colWidth * 0.6f);
                        int bHeight = (int)(idRowHeight * 0.8f);
                        int x = (int)(xCenter - (bWidth / 2.0f));
                        int y = (int)(yCenter - (bHeight / 2.0f));

                        if (x < 0) { bWidth += x; x = 0; }
                        if (y < 0) { bHeight += y; y = 0; }
                        if (x + bWidth > headerThresh.Width) bWidth = headerThresh.Width - x;
                        if (y + bHeight > headerThresh.Height) bHeight = headerThresh.Height - y;
                        if (bWidth <= 0 || bHeight <= 0) continue;

                        OpenCvSharp.Rect roi = new OpenCvSharp.Rect(x, y, bWidth, bHeight);
                        int whitePx = Cv2.CountNonZero(new Mat(headerThresh, roi));
                        Cv2.Rectangle(reviewHeader, roi, new Scalar(255, 0, 0), 1);

                        if (whitePx > maxPixels && whitePx > (bWidth * bHeight * 0.25)) { maxPixels = whitePx; selectedDigit = r; }
                    }
                    if (selectedDigit != -1)
                    {
                        scannedId += selectedDigit.ToString();
                        float xCenter = idGridStartX + (c * colWidth) + (colWidth / 2.0f);
                        float yCenter = (selectedDigit + 2) * idRowHeight + (idRowHeight / 2.0f);
                        int bWidth = (int)(colWidth * 0.6f);
                        int bHeight = (int)(idRowHeight * 0.8f);
                        int x = (int)(xCenter - (bWidth / 2.0f));
                        int y = (int)(yCenter - (bHeight / 2.0f));

                        if (x < 0) { bWidth += x; x = 0; }
                        if (y < 0) { bHeight += y; y = 0; }
                        if (x + bWidth > headerThresh.Width) bWidth = headerThresh.Width - x;
                        if (y + bHeight > headerThresh.Height) bHeight = headerThresh.Height - y;

                        Cv2.Rectangle(reviewHeader, new OpenCvSharp.Rect(x, y, bWidth, bHeight), new Scalar(0, 255, 0), 2);
                    }
                    else
                    {
                        scannedId += "?";
                    }
                }

                string finalStudentId = scannedId;
                if (scannedId.Length == 5) finalStudentId = scannedId.Substring(1, 4);

                // 🌟 ระบบแจ้งเตือนแสกนซ้ำก่อนทำการตรวจ
                var matchedStudent = _students?.FirstOrDefault(s => s.StudentId != null && s.StudentId.EndsWith(finalStudentId));
                string studentNameDisplay = matchedStudent != null ? matchedStudent.StudentName : "ไม่พบชื่อในระบบ (กรุณาเช็ครหัสนักเรียน)";

                bool allowUpdate = true;
                if (matchedStudent != null && matchedStudent.IsGraded)
                {
                    var result = MessageBox.Show(
                        $"รหัสนักเรียน {finalStudentId} ({matchedStudent.StudentName})\nมีคะแนนถูกบันทึกไว้แล้ว ({matchedStudent.Score} คะแนน)\n\nคุณต้องการตรวจและบันทึกคะแนนทับใหม่หรือไม่?",
                        "พบข้อมูลซ้ำ", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                    if (result == MessageBoxResult.No) allowUpdate = false;
                }

                var iPts = OrderPoints(instrBox);
                float iMaxWidth = (float)Math.Max(Math.Sqrt(Math.Pow(iPts[1].X - iPts[0].X, 2) + Math.Pow(iPts[1].Y - iPts[0].Y, 2)), Math.Sqrt(Math.Pow(iPts[2].X - iPts[3].X, 2) + Math.Pow(iPts[2].Y - iPts[3].Y, 2)));
                float iMaxHeight = (float)Math.Max(Math.Sqrt(Math.Pow(iPts[3].X - iPts[0].X, 2) + Math.Pow(iPts[3].Y - iPts[0].Y, 2)), Math.Sqrt(Math.Pow(iPts[2].X - iPts[1].X, 2) + Math.Pow(iPts[2].Y - iPts[1].Y, 2)));

                Mat instrWarped = WarpBox(imgOriginal, instrBox, (int)iMaxWidth, (int)iMaxHeight);
                Mat instrGray = new Mat(); Cv2.CvtColor(instrWarped, instrGray, ColorConversionCodes.BGR2GRAY);
                Mat instrThresh = new Mat(); Cv2.Threshold(instrGray, instrThresh, 150, 255, ThresholdTypes.BinaryInv);
                Mat reviewInstr = new Mat(); Cv2.CvtColor(instrWarped, reviewInstr, ColorConversionCodes.BGR2RGB);

                int scannedSet = -1;
                int maxSetPx = 0;
                float setStartX = iMaxWidth * 0.328f;
                float setGap = iMaxWidth * 0.104f;
                float setY = iMaxHeight * 0.892f;
                float setBoxSize = iMaxHeight * 0.166f;

                for (int i = 0; i < 6; i++)
                {
                    int x = (int)(setStartX + (i * setGap) - (setBoxSize / 2));
                    int y = (int)(setY - (setBoxSize / 2));
                    int w = (int)setBoxSize;
                    int h = (int)setBoxSize;
                    if (x < 0) { w += x; x = 0; }
                    if (y < 0) { h += y; y = 0; }
                    if (x + w > instrThresh.Width) w = instrThresh.Width - x;
                    if (y + h > instrThresh.Height) h = instrThresh.Height - y;
                    if (w <= 0 || h <= 0) continue;

                    OpenCvSharp.Rect roi = new OpenCvSharp.Rect(x, y, w, h);
                    int whitePx = Cv2.CountNonZero(new Mat(instrThresh, roi));
                    Cv2.Rectangle(reviewInstr, roi, new Scalar(255, 0, 0), 1);
                    if (whitePx > maxSetPx && whitePx > (w * h * 0.20)) { maxSetPx = whitePx; scannedSet = i + 1; }
                }

                if (scannedSet != -1)
                {
                    int x = (int)(setStartX + ((scannedSet - 1) * setGap) - (setBoxSize / 2));
                    int y = (int)(setY - (setBoxSize / 2));
                    int w = (int)setBoxSize;
                    int h = (int)setBoxSize;
                    if (x < 0) { w += x; x = 0; }
                    if (y < 0) { h += y; y = 0; }
                    if (x + w > instrThresh.Width) w = instrThresh.Width - x;
                    if (y + h > instrThresh.Height) h = instrThresh.Height - y;
                    Cv2.Rectangle(reviewInstr, new OpenCvSharp.Rect(x, y, w, h), new Scalar(0, 255, 0), 2);
                }

                var qPts = OrderPoints(questionBox);
                float qMaxWidth = (float)Math.Max(Math.Sqrt(Math.Pow(qPts[1].X - qPts[0].X, 2) + Math.Pow(qPts[1].Y - qPts[0].Y, 2)), Math.Sqrt(Math.Pow(qPts[2].X - qPts[3].X, 2) + Math.Pow(qPts[2].Y - qPts[3].Y, 2)));
                float qMaxHeight = (float)Math.Max(Math.Sqrt(Math.Pow(qPts[3].X - qPts[0].X, 2) + Math.Pow(qPts[3].Y - qPts[0].Y, 2)), Math.Sqrt(Math.Pow(qPts[2].X - qPts[1].X, 2) + Math.Pow(qPts[2].Y - qPts[1].Y, 2)));

                Mat qWarped = WarpBox(imgOriginal, questionBox, (int)qMaxWidth, (int)qMaxHeight);
                Mat qGray = new Mat(); Cv2.CvtColor(qWarped, qGray, ColorConversionCodes.BGR2GRAY);
                Mat qThresh = new Mat(); Cv2.Threshold(qGray, qThresh, 150, 255, ThresholdTypes.BinaryInv);
                Mat reviewQuestions = new Mat(); Cv2.CvtColor(qWarped, reviewQuestions, ColorConversionCodes.BGR2RGB);

                int totalQuestions = _currentSubject != null ? _currentSubject.TotalQuestions : 50;
                if (totalQuestions <= 0) totalQuestions = 50;
                int[] studentAnswers = new int[totalQuestions];

                int itemsPerCol = 25;
                int totalCols = (int)Math.Ceiling((double)totalQuestions / itemsPerCol);
                if (totalCols == 0) totalCols = 1;

                float topMargin = qMaxHeight * 0.042f;
                float bottomMargin = qMaxHeight * 0.005f;
                float rowHeight = (qMaxHeight - topMargin - bottomMargin) / 25.0f;
                float bubbleWidth = qMaxWidth * 0.038f;
                float bubbleGap = qMaxWidth * 0.040f;

                for (int q = 0; q < totalQuestions; q++)
                {
                    int col = q / itemsPerCol;
                    int row = q % itemsPerCol;
                    float startX = 0;

                    if (totalCols == 4)
                    {
                        if (col == 0) startX = qMaxWidth * 0.065f; else if (col == 1) startX = qMaxWidth * 0.308f; else if (col == 2) startX = qMaxWidth * 0.550f; else startX = qMaxWidth * 0.793f;
                    }
                    else if (totalCols == 3)
                    {
                        if (col == 0) startX = qMaxWidth * 0.065f; else if (col == 1) startX = qMaxWidth * 0.388f; else startX = qMaxWidth * 0.711f;
                    }
                    else if (totalCols == 2)
                    {
                        startX = (col == 0) ? qMaxWidth * 0.065f : qMaxWidth * 0.550f;
                    }
                    else
                    {
                        startX = qMaxWidth * 0.065f;
                    }

                    int startY = (int)(topMargin + (row * rowHeight));
                    int bWidth = (int)bubbleWidth;
                    int rHeight = (int)rowHeight;
                    int maxPixels = 0;
                    int selectedChoice = -1;
                    int minRequiredPixels = Math.Max(120, (int)(bWidth * rHeight * 0.20));

                    for (int c = 0; c < 4; c++)
                    {
                        int x = (int)(startX + (c * bubbleGap));
                        int y = startY;
                        int w = bWidth, h = rHeight;
                        if (x < 0) { w += x; x = 0; }
                        if (y < 0) { h += y; y = 0; }
                        if (x + w > qThresh.Width) w = qThresh.Width - x;
                        if (y + h > qThresh.Height) h = qThresh.Height - y;
                        if (w <= 0 || h <= 0) continue;

                        OpenCvSharp.Rect roiRect = new OpenCvSharp.Rect(x, y, w, h);
                        Mat bubbleROI = new Mat(qThresh, roiRect);

                        int whitePixels = Cv2.CountNonZero(bubbleROI);
                        Cv2.Rectangle(reviewQuestions, roiRect, new Scalar(255, 0, 0), 1);

                        if (whitePixels > maxPixels && whitePixels > minRequiredPixels)
                        {
                            maxPixels = whitePixels; selectedChoice = c + 1;
                        }
                    }

                    studentAnswers[q] = selectedChoice;

                    if (selectedChoice != -1)
                    {
                        int x = (int)(startX + ((selectedChoice - 1) * bubbleGap));
                        int w = bWidth, h = rHeight;
                        if (x < 0) { w += x; x = 0; }
                        if (startY < 0) { h += startY; startY = 0; }
                        if (x + w > qThresh.Width) w = qThresh.Width - x;
                        if (startY + h > qThresh.Height) h = qThresh.Height - startY;
                        Cv2.Rectangle(reviewQuestions, new OpenCvSharp.Rect(x, startY, w, h), new Scalar(0, 255, 0), 2);
                    }
                }

                int score = 0;
                bool gradingSuccess = false;
                string gradingMsg = "";

                if (scannedSet != -1 && _currentSubject != null)
                {
                    int[] answerKey = GetAnswerKey(_currentSubject.SubjectCode, scannedSet, totalQuestions);
                    if (answerKey != null)
                    {
                        for (int q = 0; q < totalQuestions; q++)
                        {
                            if (studentAnswers[q] == answerKey[q] && studentAnswers[q] != 0) score++;
                        }
                        gradingSuccess = true;

                        // 🌟 อัปเดตตารางเฉพาะตอนที่อนุญาตให้ทับข้อมูล
                        if (matchedStudent != null && allowUpdate)
                        {
                            matchedStudent.Score = score;
                            matchedStudent.IsGraded = true;
                            DgStudentScores.Items.Refresh();
                        }
                    }
                    else
                    {
                        gradingMsg = $"\n⚠️ คำเตือน: ยังไม่ได้บันทึกเฉลย 'ชุดที่ {scannedSet}' ไว้ในฐานข้อมูล!";
                    }
                }
                else if (scannedSet == -1)
                {
                    gradingMsg = "\n⚠️ ไม่สามารถตรวจข้อสอบได้เนื่องจาก 'รหัสชุดข้อสอบ' ไม่ถูกระบุ";
                }

                int targetW = reviewQuestions.Width;
                Cv2.Resize(reviewHeader, reviewHeader, new OpenCvSharp.Size(targetW, (int)(reviewHeader.Height * ((double)targetW / reviewHeader.Width))));
                Cv2.Resize(reviewInstr, reviewInstr, new OpenCvSharp.Size(targetW, (int)(reviewInstr.Height * ((double)targetW / reviewInstr.Width))));
                Mat finalReview = new Mat();
                Cv2.VConcat(new[] { reviewHeader, reviewInstr, reviewQuestions }, finalReview);

                ImgPreview.Source = finalReview.ToWriteableBitmap();

                TxtPreviewStatus.Visibility = Visibility.Visible;
                TxtPreviewStatus.Text = "✅ ประมวลผลสำเร็จ เลื่อนและซูมดูภาพได้เลย";

                string finalMsg = $"✨ สแกนกระดาษคำตอบสำเร็จ!\n\n" +
                                  $"รหัสนักเรียน: {finalStudentId}\n" +
                                  $"ชื่อ-นามสกุล: {studentNameDisplay}\n" +
                                  $"ชุดข้อสอบ: {(scannedSet != -1 ? scannedSet.ToString() : "ไม่พบการฝน")}\n" +
                                  $"จำนวนข้อสอบ: {totalQuestions} ข้อ\n\n";

                if (gradingSuccess)
                {
                    if (!allowUpdate) finalMsg += $"⚠️ ข้ามการอัปเดตคะแนน (ยังคงใช้คะแนนเดิม: {matchedStudent.Score})";
                    else finalMsg += $"🏆 คะแนนที่ได้: {score} / {totalQuestions} คะแนน";
                }
                else
                {
                    finalMsg += gradingMsg;
                }

                MessageBox.Show(finalMsg, "OMR Engine - SIBSIB");

                headerWarped.Dispose(); headerGray.Dispose(); headerThresh.Dispose(); reviewHeader.Dispose();
                instrWarped.Dispose(); instrGray.Dispose(); instrThresh.Dispose(); reviewInstr.Dispose();
                qWarped.Dispose(); qGray.Dispose(); qThresh.Dispose(); reviewQuestions.Dispose();
                finalReview.Dispose();
            }
            else
            {
                MessageBox.Show($"พบกรอบข้อมูลเพียง {mainBoxes.Count} ส่วน (ต้องการ 3 ส่วน: หัวกระดาษ, คำแนะนำ, ข้อสอบ)\nกรุณาถ่ายภาพให้เห็นกรอบตารางชัดเจนทั้งหน้าครับ", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            imgOriginal.Dispose(); imgGray.Dispose(); imgBlurred.Dispose(); imgCanny.Dispose(); kernel.Dispose();
        }

        // ==========================================
        // 🖨️ ระบบพิมพ์รายงานสรุปผลคะแนน
        // ==========================================
        private void BtnPrintScores_Click(object sender, RoutedEventArgs e)
        {
            if (_currentSubject == null || _students == null || _students.Count == 0)
            {
                MessageBox.Show("ไม่มีข้อมูลนักเรียนให้พิมพ์รายงาน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 🌟 ส่งแค่ _dbPath ไปให้หน้า Report ดึงข้อมูลโลโก้และโรงเรียนเอง
            ScoreReportWindow reportWindow = new ScoreReportWindow(_students, _currentSubject, _dbPath);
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
                    using (var delCmd = new SqliteCommand("DELETE FROM ExamResults WHERE SubjectCode = @code", connection))
                    {
                        delCmd.Parameters.AddWithValue("@code", _currentSubject.SubjectCode);
                        delCmd.ExecuteNonQuery();
                    }

                    // 🌟 บันทึกเฉพาะคนที่ถูกตรวจแล้วเท่านั้น (ป้องกันข้อมูล 0 ทับคะแนนจริง)
                    string insertQuery = "INSERT INTO ExamResults (SubjectCode, StudentId, Score) VALUES (@code, @studentId, @score)";
                    foreach (var student in _students.Where(s => s.IsGraded))
                    {
                        using (var cmd = new SqliteCommand(insertQuery, connection))
                        {
                            cmd.Parameters.AddWithValue("@code", _currentSubject.SubjectCode);
                            cmd.Parameters.AddWithValue("@studentId", student.StudentId);
                            cmd.Parameters.AddWithValue("@score", student.Score);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
                MessageBox.Show("บันทึกผลคะแนนเรียบร้อยแล้ว!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาด: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}