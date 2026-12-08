using System;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;

namespace StudentTest.Views
{
    public partial class PrintPreviewWindow : Window
    {
        private readonly FixedDocument _fixedDoc;
        private readonly bool _isLandscape;
        private readonly string _jobTitle;

        public PrintPreviewWindow(FlowDocument flowDoc, string title, bool isLandscape = false)
        {
            InitializeComponent();
            _isLandscape = isLandscape;
            _jobTitle = title;
            Title = title + " - StudentTest";
            TxtDocTitle.Text = title;

            Size pageSize = isLandscape ? new Size(1123, 794) : new Size(794, 1123);
            flowDoc.PageWidth = pageSize.Width;
            flowDoc.PageHeight = pageSize.Height;
            flowDoc.ColumnWidth = pageSize.Width;

            _fixedDoc = ConvertFlowToFixed(flowDoc, pageSize);
            DocViewer.Document = _fixedDoc;
        }

        private static FixedDocument ConvertFlowToFixed(FlowDocument flowDoc, Size pageSize)
        {
            var fixedDoc = new FixedDocument();
            fixedDoc.DocumentPaginator.PageSize = pageSize;

            IDocumentPaginatorSource dps = flowDoc;
            DocumentPaginator paginator = dps.DocumentPaginator;
            paginator.PageSize = pageSize;
            paginator.ComputePageCount();

            for (int i = 0; i < paginator.PageCount; i++)
            {
                DocumentPage page = paginator.GetPage(i);
                var fixedPage = new FixedPage
                {
                    Width = pageSize.Width,
                    Height = pageSize.Height,
                    Background = System.Windows.Media.Brushes.White
                };

                var host = new System.Windows.Shapes.Rectangle
                {
                    Width = pageSize.Width,
                    Height = pageSize.Height,
                    Fill = new System.Windows.Media.VisualBrush(page.Visual)
                    {
                        Stretch = System.Windows.Media.Stretch.None,
                        AlignmentX = System.Windows.Media.AlignmentX.Left,
                        AlignmentY = System.Windows.Media.AlignmentY.Top
                    }
                };
                fixedPage.Children.Add(host);
                fixedPage.Measure(pageSize);
                fixedPage.Arrange(new Rect(pageSize));
                fixedPage.UpdateLayout();

                var pc = new PageContent();
                ((IAddChild)pc).AddChild(fixedPage);
                fixedDoc.Pages.Add(pc);
            }

            return fixedDoc;
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new PrintDialog();
                dlg.PrintTicket.PageOrientation = _isLandscape ? PageOrientation.Landscape : PageOrientation.Portrait;
                if (dlg.ShowDialog() == true)
                {
                    dlg.PrintDocument(_fixedDoc.DocumentPaginator, _jobTitle);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถสั่งพิมพ์ได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

