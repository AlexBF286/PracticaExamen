using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;

// Llibreries EmguCV
using Emgu.CV;
using Emgu.CV.Util;
using Emgu.CV.Structure;

// Llibreries PDFSharp (Versió GDI instal·lada)
using PdfSharp.Pdf;
using PdfSharp.Drawing;

namespace PracticaExamen
{
    public partial class Form1 : Form
    {
        Mat _imatgeActual;
        string _rutaImatgeOriginal;
        List<Peca> _llistaPeces = new List<Peca>();
        string _tipusDetectat = "";

        public Form1()
        {
            InitializeComponent();
        }

        private Bitmap MatToBitmap(Mat mat)
        {
            byte[] buffer = CvInvoke.Imencode(".jpg", mat);
            using (MemoryStream ms = new MemoryStream(buffer))
            {
                return new Bitmap(ms);
            }
        }

        private void RefrescarGraella(IEnumerable<Peca> dades)
        {
            dataGridView1.DataSource = null;
            dataGridView1.DataSource = dades.ToList();
        }

        // 1. CARREGAR (Amb suport per a formats no natius com .avif)
        private void btnCarregar1_Click(object sender, EventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog();
            ofd.Filter = "Imatges|*.jpg;*.jpeg;*.png;*.bmp;*.avif";
            if (ofd.ShowDialog() == DialogResult.OK)
            {
                _rutaImatgeOriginal = ofd.FileName;
                try
                {
                    _imatgeActual = CvInvoke.Imread(_rutaImatgeOriginal, Emgu.CV.CvEnum.ImreadModes.AnyColor);
                    if (_imatgeActual == null || _imatgeActual.IsEmpty)
                    {
                        using (Bitmap bmp = new Bitmap(_rutaImatgeOriginal))
                        {
                            _imatgeActual = bmp.ToImage<Bgr, byte>().Mat;
                        }
                    }
                    pictureBox1.Image = MatToBitmap(_imatgeActual);
                }
                catch (Exception ex) { MessageBox.Show("Error: " + ex.Message); }
            }
        }

        // 2, 3, 4 - PREPROCESSAT
        private void btnGris1_Click(object sender, EventArgs e)
        {
            if (_imatgeActual == null) return;
            Mat gris = new Mat();
            CvInvoke.CvtColor(_imatgeActual, gris, Emgu.CV.CvEnum.ColorConversion.Bgr2Gray);
            _imatgeActual = gris;
            pictureBox1.Image = MatToBitmap(_imatgeActual);
        }

        private void btnSuavitzat1_Click(object sender, EventArgs e)
        {
            if (_imatgeActual == null) return;
            Mat blur = new Mat();
            CvInvoke.GaussianBlur(_imatgeActual, blur, new Size(5, 5), 1);
            _imatgeActual = blur;
            pictureBox1.Image = MatToBitmap(_imatgeActual);
        }

        private void btnSegmentacio1_Click(object sender, EventArgs e)
        {
            if (_imatgeActual == null) return;
            Mat edges = new Mat();
            CvInvoke.Canny(_imatgeActual, edges, 50, 150);
            _imatgeActual = edges;
            pictureBox1.Image = MatToBitmap(_imatgeActual);
        }

        // 5. ANALITZAR (Detecció de formes)
        private void btnContorn1_Click(object sender, EventArgs e)
        {
            if (_imatgeActual == null) return;
            Mat original = CvInvoke.Imread(_rutaImatgeOriginal, Emgu.CV.CvEnum.ImreadModes.AnyColor);
            VectorOfVectorOfPoint contorns = new VectorOfVectorOfPoint();
            CvInvoke.FindContours(_imatgeActual, contorns, null, Emgu.CV.CvEnum.RetrType.External, Emgu.CV.CvEnum.ChainApproxMethod.ChainApproxSimple);

            _tipusDetectat = "Desconegut";
            for (int i = 0; i < contorns.Size; i++)
            {
                double area = CvInvoke.ContourArea(contorns[i]);
                if (area < 500) continue;
                VectorOfPoint approx = new VectorOfPoint();
                CvInvoke.ApproxPolyDP(contorns[i], approx, 0.04 * CvInvoke.ArcLength(contorns[i], true), true);

                if (approx.Size == 3) _tipusDetectat = "Triangle";
                else if (approx.Size == 4) _tipusDetectat = "Rectangle";
                else if (approx.Size >= 5) _tipusDetectat = "Cercle";

                CvInvoke.Rectangle(original, CvInvoke.BoundingRectangle(approx), new MCvScalar(0, 0, 255), 2);
            }
            pictureBox1.Image = MatToBitmap(original);
            MessageBox.Show("Detectat: " + _tipusDetectat);
        }

        // 6. AFEGIR
        private void btnAfegir1_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_tipusDetectat) || _tipusDetectat == "Desconegut") return;
            _llistaPeces.Add(new Peca(_tipusDetectat));
            RefrescarGraella(_llistaPeces);
        }

        // 7. FILTRE DINÀMIC
        private void tbCerca1_TextChanged(object sender, EventArgs e)
        {
            string f = tbCerca1.Text.ToLower();
            RefrescarGraella(_llistaPeces.Where(p => p.Tipus.ToLower().Contains(f)));
        }

        // 8. GENERAR PDF I OBRIR AMB GOOGLE/NAVEGADOR
        private void btnInforme1_Click(object sender, EventArgs e)
        {
            if (dataGridView1.Rows.Count == 0) return;

            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "PDF Files|*.pdf";
            sfd.FileName = "Resultats_Examen.pdf";

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    PdfDocument doc = new PdfDocument();
                    PdfPage page = doc.AddPage();
                    XGraphics gfx = XGraphics.FromPdfPage(page);

                    // Fonts (Funcionen perquè tens PdfSharp-gdi)
                    XFont fontTitol = new XFont("Verdana", 20, XFontStyleEx.Bold);
                    XFont fontText = new XFont("Verdana", 12, XFontStyleEx.Regular);

                    gfx.DrawString("Resum de Peces Detectades", fontTitol, XBrushes.Black, new XRect(0, 40, page.Width, 40), XStringFormats.Center);

                    int y = 100;
                    foreach (DataGridViewRow row in dataGridView1.Rows)
                    {
                        if (row.Cells["Tipus"].Value != null)
                        {
                            string l = $"{row.Cells["Tipus"].Value} - {row.Cells["Data"].Value}";
                            gfx.DrawString(l, fontText, XBrushes.Black, 50, y);
                            y += 25;
                        }
                    }

                    // Guardem i tanquem el document completament
                    doc.Save(sfd.FileName);
                    doc.Dispose();

                    // Obrir el PDF amb el programa predeterminat (sol ser Google Chrome)
                    Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al generar o obrir el PDF: " + ex.Message);
                }
            }
        }
    }
}