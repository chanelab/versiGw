using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Text;
using System.Windows.Forms;

namespace projectucp1
{
    public partial class FormLaporan : Form
    {
        private readonly string con = "Data Source=MSI;Initial Catalog=TOKO_ROTI;Integrated Security=True";
        private readonly string username;
        private readonly string role;

        private PrintDocument printDocumentLaporan;
        private string laporanText;

        public FormLaporan(string user, string role)
        {
            InitializeComponent();
            this.username = user;
            this.role = role;
        }

        private void FormLaporan_Load(object sender, EventArgs e)
        {
            LoadLaporan();
        }

        private void LoadLaporan()
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(con))
                {
                    conn.Open();
                    string query = @"
                        SELECT 
                            t.transaksiID AS 'Nomor Transaksi',
                            t.tanggal AS 'Tanggal',
                            t.totalHarga AS 'Total Transaksi',
                            p.namaProduk AS 'Nama Produk',
                            dt.jumlah AS 'Jumlah',
                            dt.hargaSatuan AS 'Harga Satuan',
                            dt.total AS 'Subtotal'
                        FROM transaksi t
                        INNER JOIN detailTransaksi dt ON t.transaksiID = dt.transaksiID
                        INNER JOIN produk p ON dt.produkID = p.produkID
                        ORDER BY t.tanggal DESC, t.transaksiID DESC";

                    SqlDataAdapter adapter = new SqlDataAdapter(query, conn);
                    DataTable dataTable = new DataTable();
                    adapter.Fill(dataTable);

                    if (dataTable.Rows.Count > 0)
                    {
                        dataGridView1.DataSource = dataTable;
                        // Prevent overlapping by using fixed column widths
                        dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
                        if (dataGridView1.Columns.Contains("Nomor Transaksi")) dataGridView1.Columns["Nomor Transaksi"].Width = 90;
                        if (dataGridView1.Columns.Contains("Tanggal")) dataGridView1.Columns["Tanggal"].Width = 120;
                        if (dataGridView1.Columns.Contains("Total Transaksi")) dataGridView1.Columns["Total Transaksi"].Width = 100;
                        if (dataGridView1.Columns.Contains("Nama Produk")) dataGridView1.Columns["Nama Produk"].Width = 220;
                        if (dataGridView1.Columns.Contains("Jumlah")) dataGridView1.Columns["Jumlah"].Width = 60;
                        if (dataGridView1.Columns.Contains("Harga Satuan")) dataGridView1.Columns["Harga Satuan"].Width = 100;
                        if (dataGridView1.Columns.Contains("Subtotal")) dataGridView1.Columns["Subtotal"].Width = 100;

                        lblStatus.Text = $"Total: {dataTable.Rows.Count} item transaksi";
                    }
                    else
                    {
                        dataGridView1.DataSource = null;
                        lblStatus.Text = "Belum ada data transaksi";
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading report: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                lblStatus.Text = "Error: " + ex.Message;
            }
        }
        private void btnRefresh_Click(object sender, EventArgs e)
        {
            LoadLaporan();
        }

        private void BtnKembali_Click(object sender, EventArgs e)
        {
            this.Close();
            new FormAdminMenu(username, role).Show();
        }

        private string GenerateLaporanText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("LAPORAN DETAIL TRANSAKSI");
            sb.AppendLine(new string('-', 80));
            sb.AppendLine(string.Format("{0,-10}{1,-16}{2,-30}{3,6}{4,12}{5,12}", "ID", "Tanggal", "Produk", "Qty", "Harga", "Total"));
            sb.AppendLine(new string('-', 80));

            using (SqlConnection conn = new SqlConnection(con))
            {
                string query = @"SELECT t.transaksiID, t.tanggal, p.namaProduk, d.jumlah, d.hargaSatuan, (d.jumlah * d.hargaSatuan) as total
                                 FROM transaksi t
                                 JOIN detailTransaksi d ON t.transaksiID = d.transaksiID
                                 JOIN produk p ON d.produkID = p.produkID";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    conn.Open();
                    using (SqlDataReader dr = cmd.ExecuteReader())
                    {
                        while (dr.Read())
                        {
                            string id = dr["transaksiID"].ToString();
                            string tanggal = Convert.ToDateTime(dr["tanggal"]).ToString("dd/MM/yyyy");
                            string produk = dr["namaProduk"].ToString();
                            string jumlah = dr["jumlah"].ToString();
                            decimal harga = dr["hargaSatuan"] != DBNull.Value ? Convert.ToDecimal(dr["hargaSatuan"]) : 0m;
                            decimal total = dr["total"] != DBNull.Value ? Convert.ToDecimal(dr["total"]) : 0m;

                            sb.AppendLine(string.Format("{0,-10}{1,-16}{2,-30}{3,6}{4,12}{5,12}",
                                id,
                                tanggal,
                                produk.Length > 30 ? produk.Substring(0, 27) + "..." : produk,
                                jumlah,
                                harga.ToString("N0"),
                                total.ToString("N0")
                            ));
                        }
                    }
                }
            }
            return sb.ToString();
        }

        private void btnCetakLaporan_Click(object sender, EventArgs e)
        {
            laporanText = GenerateLaporanText();
            printDocumentLaporan = new PrintDocument();
            printDocumentLaporan.PrintPage += PrintDocumentLaporan_PrintPage;

            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Document = printDocumentLaporan;
            preview.ShowDialog();
        }

        private void BtnCetakLaporan_Click(object sender, EventArgs e)
        {
            btnCetakLaporan_Click(sender, e);
        }

        private void PrintDocumentLaporan_PrintPage(object sender, PrintPageEventArgs e)
        {
            e.Graphics.DrawString(laporanText, new Font("Consolas", 9), Brushes.Black, 20, 20);
        }
    }
}
