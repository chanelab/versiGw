using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Text;
using System.Windows.Forms;

namespace projectucp1
{
    public partial class FormTransaksi : Form
    {
        private readonly string con = "Data Source=MSI;Initial Catalog=TOKO_ROTI;Integrated Security=True";
        private readonly string username;
        private readonly string role;

        DataTable keranjang = new DataTable();
        private int lastTransactionID = 0; // Menyimpan ID transaksi terakhir untuk cetak struk
        private decimal lastTotal = 0;
        private decimal lastBayar = 0;

        private PrintDocument printDocumentStruk;
        private string strukText;

        public FormTransaksi(string user, string role)
        {
            InitializeComponent();
            username = user;
            this.role = role;
        }

        private void FormTransaksi_Load(object sender, EventArgs e)
        {
            lblNamaKasir.Text = $"{role}: {username}";
            keranjang.Columns.Add("produkID");
            keranjang.Columns.Add("nama");
            keranjang.Columns.Add("harga");
            keranjang.Columns.Add("qty");

            dgvKeranjang.DataSource = keranjang;

            LoadProduk();
            UpdateTotal();
        }

        void LoadProduk()
        {
            using (SqlConnection conn = new SqlConnection(con))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand("SELECT * FROM produk WHERE stok > 0 ORDER BY namaProduk", conn);
                SqlDataReader r = cmd.ExecuteReader();

                while (r.Read())
                {
                    cmbProduk.Items.Add(r["produkID"] + " - " + r["namaProduk"]);
                }
            }
        }

        private int GetProductStock(int produkID)
        {
            using (SqlConnection conn = new SqlConnection(con))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand("SELECT stok FROM produk WHERE produkID=@id", conn);
                cmd.Parameters.AddWithValue("@id", produkID);
                var result = cmd.ExecuteScalar();
                return result != null ? (int)result : 0;
            }
        }

        private void btnTambah_Click(object sender, EventArgs e)
        {
            if (cmbProduk.SelectedIndex < 0)
            {
                MessageBox.Show("Pilih produk terlebih dahulu", "Peringatan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!int.TryParse(txtQty.Text, out int qty) || qty <= 0)
            {
                MessageBox.Show("Jumlah harus berupa angka positif", "Validasi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string[] split = cmbProduk.Text.Split('-');
                int id = int.Parse(split[0].Trim());

                int availableStock = GetProductStock(id);
                if (qty > availableStock)
                {
                    MessageBox.Show($"Stok tidak cukup. Stok tersedia: {availableStock}", "Peringatan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using (SqlConnection conn = new SqlConnection(con))
                {
                    conn.Open();

                    SqlCommand cmd = new SqlCommand("SELECT * FROM produk WHERE produkID=@id", conn);
                    cmd.Parameters.AddWithValue("@id", id);

                    var r = cmd.ExecuteReader();
                    if (r.Read())
                    {
                        keranjang.Rows.Add(
                            id,
                            r["namaProduk"],
                            r["harga"],
                            qty
                        );
                    }
                }

                txtQty.Clear();
                cmbProduk.SelectedIndex = -1;
                UpdateTotal();
                MessageBox.Show("Produk berhasil ditambah ke keranjang", "Sukses", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnSimpan_Click(object sender, EventArgs e)
        {
            if (keranjang.Rows.Count == 0)
            {
                MessageBox.Show("Keranjang kosong, tambah produk terlebih dahulu", "Peringatan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Parse txtBayar yang sudah diformat (hapus titik)
            string bayarText = txtBayar.Text.Replace(".", "");
            if (!decimal.TryParse(bayarText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal bayar) || bayar <= 0)
            {
                MessageBox.Show("Jumlah pembayaran tidak valid", "Validasi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            decimal total = 0;
            foreach (DataRow row in keranjang.Rows)
            {
                total += decimal.Parse(row["harga"].ToString()) * int.Parse(row["qty"].ToString());
            }

            if (bayar < total)
            {
                MessageBox.Show($"Pembayaran kurang. Total: {total:C}, Bayar: {bayar:C}", "Peringatan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult result = MessageBox.Show($"Lanjutkan transaksi?\nTotal: {total:C}\nBayar: {bayar:C}", "Konfirmasi Transaksi", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes)
                return;

            using (SqlConnection conn = new SqlConnection(con))
            {
                conn.Open();
                SqlTransaction trans = conn.BeginTransaction();

                try
                {
                    SqlCommand cmd = new SqlCommand(
                        "INSERT INTO transaksi(tanggal, totalHarga, kasirID) OUTPUT INSERTED.transaksiID VALUES(GETDATE(), @total, @kasirID)",
                        conn, trans);

                    cmd.Parameters.AddWithValue("@total", total);
                    cmd.Parameters.AddWithValue("@kasirID", 1);

                    object transaksiIDObj = cmd.ExecuteScalar();
                    if (transaksiIDObj == null || transaksiIDObj is DBNull)
                    {
                        trans.Rollback();
                        MessageBox.Show("Gagal membuat nomor transaksi", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    int transaksiID;
                    try
                    {
                        transaksiID = Convert.ToInt32(Convert.ToInt64(transaksiIDObj));
                    }
                    catch
                    {
                        trans.Rollback();
                        MessageBox.Show("Tipe data transaksiID tidak valid", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    foreach (DataRow row in keranjang.Rows)
                    {
                        int produkID;
                        try
                        {
                            object produkIDObj = row["produkID"];
                            if (produkIDObj == null || produkIDObj is DBNull)
                            {
                                trans.Rollback();
                                MessageBox.Show("produkID tidak valid di keranjang", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                return;
                            }
                            produkID = Convert.ToInt32(Convert.ToInt64(produkIDObj));
                        }
                        catch
                        {
                            trans.Rollback();
                            MessageBox.Show("Tipe data produkID tidak valid", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        int qty;
                        try
                        {
                            object qtyObj = row["qty"];
                            if (qtyObj == null || qtyObj is DBNull)
                            {
                                trans.Rollback();
                                MessageBox.Show("Qty tidak valid di keranjang", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                return;
                            }
                            qty = Convert.ToInt32(Convert.ToInt64(qtyObj));
                        }
                        catch
                        {
                            trans.Rollback();
                            MessageBox.Show("Tipe data qty tidak valid", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        // PERBAIKAN: Casting aman untuk hargaSatuan
                        decimal hargaSatuan;
                        try
                        {
                            object hargaObj = row["harga"];
                            if (hargaObj == null || hargaObj is DBNull)
                            {
                                trans.Rollback();
                                MessageBox.Show("Harga tidak valid di keranjang", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                return;
                            }
                            hargaSatuan = Convert.ToDecimal(hargaObj);
                        }
                        catch
                        {
                            trans.Rollback();
                            MessageBox.Show("Tipe data harga tidak valid", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        decimal subtotal = hargaSatuan * qty;

                        // Insert ke detailTransaksi
                        SqlCommand d = new SqlCommand(
                            "INSERT INTO detailTransaksi (transaksiID, produkID, jumlah, hargaSatuan, total) VALUES (@tid, @pid, @qty, @harga, @subtotal)",
                            conn, trans);

                        d.Parameters.AddWithValue("@tid", transaksiID);
                        d.Parameters.AddWithValue("@pid", produkID);
                        d.Parameters.AddWithValue("@qty", qty);
                        d.Parameters.AddWithValue("@harga", hargaSatuan);
                        d.Parameters.AddWithValue("@subtotal", subtotal);
                        d.ExecuteNonQuery();

                        // PERBAIKAN: Casting aman untuk currentStock
                        SqlCommand checkStock = new SqlCommand("SELECT stok FROM produk WHERE produkID=@id", conn, trans);
                        checkStock.Parameters.AddWithValue("@id", produkID);
                        object stockObj = checkStock.ExecuteScalar();

                        int currentStock;
                        try
                        {
                            if (stockObj == null || stockObj is DBNull)
                            {
                                trans.Rollback();
                                MessageBox.Show($"Produk ID {produkID} tidak ditemukan atau stok tidak valid", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                return;
                            }
                            currentStock = Convert.ToInt32(Convert.ToInt64(stockObj));
                        }
                        catch
                        {
                            trans.Rollback();
                            MessageBox.Show($"Tipe data stok produk ID {produkID} tidak valid", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        // Validasi stok tidak boleh minus
                        if (currentStock < qty)
                        {
                            trans.Rollback();
                            MessageBox.Show($"Stok produk ID {produkID} tidak cukup. Stok tersedia: {currentStock}, diminta: {qty}", "Peringatan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        // Update stok
                        SqlCommand u = new SqlCommand(
                            "UPDATE produk SET stok = stok - @q WHERE produkID=@id",
                            conn, trans);

                        u.Parameters.AddWithValue("@q", qty);
                        u.Parameters.AddWithValue("@id", produkID);
                        u.ExecuteNonQuery();
                    }

                    trans.Commit();

                    // Simpan data untuk cetak struk
                    lastTransactionID = transaksiID;
                    lastTotal = total;
                    lastBayar = bayar;

                    // Siapkan data untuk cetak struk: isi kontrol tersembunyi dan dgvDetailTransaksi
                    try
                    {
                        // Set label kasir and populate hidden dgvDetailTransaksi from keranjang before clearing
                        lblNamaKasir.Text = username;

                        dgvDetailTransaksi.Columns.Clear();
                        dgvDetailTransaksi.Rows.Clear();
                        dgvDetailTransaksi.Columns.Add("namaProduk", "Nama Produk");
                        dgvDetailTransaksi.Columns.Add("jumlah", "Jumlah");
                        dgvDetailTransaksi.Columns.Add("hargaSatuan", "Harga Satuan");

                        foreach (DataRow row in keranjang.Rows)
                        {
                            string nama = row["nama"].ToString();
                            string jumlahStr = row["qty"].ToString();
                            string hargaStr = row["harga"].ToString();
                            dgvDetailTransaksi.Rows.Add(nama, jumlahStr, hargaStr);
                        }
                    }
                    catch { }

                    MessageBox.Show("Transaksi berhasil disimpan", "Sukses", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ResetForm();
                }
                catch (Exception ex)
                {
                    try
                    {
                        trans.Rollback();
                    }
                    catch { }
                    MessageBox.Show("Gagal transaksi: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void cmbProduk_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbProduk.SelectedIndex >= 0)
            {
                string[] split = cmbProduk.Text.Split('-');
                if (split.Length > 0 && int.TryParse(split[0].Trim(), out int id))
                {
                    using (SqlConnection conn = new SqlConnection(con))
                    {
                        conn.Open();
                        SqlCommand cmd = new SqlCommand("SELECT harga FROM produk WHERE produkID=@id", conn);
                        cmd.Parameters.AddWithValue("@id", id);
                        var harga = cmd.ExecuteScalar();
                        if (harga != null)
                        {
                            txtHarga.Text = harga.ToString();
                        }
                    }
                }
            }
        }

        private void txtBayar_TextChanged(object sender, EventArgs e)
        {
            // Format input sebagai dan hapus semua karakter selain angka
            string cleanText = System.Text.RegularExpressions.Regex.Replace(txtBayar.Text, "[^0-9]", "");

            // Format dengan titik setiap 3 digit dari belakang
            if (cleanText.Length > 0)
            {
                decimal value = decimal.Parse(cleanText);
                txtBayar.Text = value.ToString("N0", System.Globalization.CultureInfo.CreateSpecificCulture("id-ID"));

                // Set cursor ke akhir
                txtBayar.SelectionStart = txtBayar.Text.Length;
                txtBayar.SelectionLength = 0;
            }

            UpdateTotal();
        }

        private void txtBayar_KeyPress(object sender, KeyPressEventArgs e)
        {
            // Hanya terima angka, backspace, delete, dan paste
            if (!char.IsDigit(e.KeyChar) && e.KeyChar != (char)8 && e.KeyChar != (char)46)
            {
                e.Handled = true;
            }
        }

        private void UpdateTotal()
        {
            decimal total = 0;

            foreach (DataRow row in keranjang.Rows)
            {
                decimal harga = decimal.Parse(row["harga"].ToString());
                int qty = int.Parse(row["qty"].ToString());
                total += harga * qty;
            }

            lblTotal.Text = $"Total: {total:C}";

            string bayarText = txtBayar.Text.Replace(".", "");
            decimal bayar = 0;
            if (decimal.TryParse(bayarText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out bayar))
            {
                decimal kembalian = bayar - total;
                lblKembalian.Text = $"Kembalian: {kembalian:C}";
            }
            else
            {
                lblKembalian.Text = "Kembalian: 0";
            }
        }

        private void ResetForm()
        {
            keranjang.Clear();
            cmbProduk.Items.Clear();
            cmbProduk.SelectedIndex = -1;
            txtHarga.Clear();
            txtQty.Clear();
            txtBayar.Clear();
            LoadProduk();
            UpdateTotal();
        }

        private void BtnKembali_Click(object sender, EventArgs e)
        {
            this.Close();
            new FormKasirMenu(username, "kasir").Show();
        }

        private string GenerateStrukText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("TOKO ROTI RAN");
            sb.AppendLine("No. Transaksi: " + lastTransactionID.ToString());
            sb.AppendLine("Tanggal: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            sb.AppendLine("Kasir: " + lblNamaKasir.Text);
            sb.AppendLine(new string('-', 40));

            sb.AppendLine(string.Format("{0,-20}{1,6}{2,12}", "Produk", "Qty", "Harga"));
            sb.AppendLine(new string('-', 40));
            bool printedAny = false;
            if (dgvDetailTransaksi != null && dgvDetailTransaksi.Rows.Count > 0)
            {
                foreach (DataGridViewRow row in dgvDetailTransaksi.Rows)
                {
                    if (row.IsNewRow) continue;
                    string nama = row.Cells["namaProduk"].Value?.ToString() ?? string.Empty;
                    string jumlah = row.Cells["jumlah"].Value?.ToString() ?? "0";
                    decimal harga = 0m;
                    decimal.TryParse(row.Cells["hargaSatuan"].Value?.ToString() ?? "0", out harga);

                    sb.AppendLine(string.Format("{0,-20}{1,6}{2,12}",
                        nama.Length > 20 ? nama.Substring(0, 17) + "..." : nama,
                        jumlah,
                        harga.ToString("N0")
                    ));
                    printedAny = true;
                }
            }

            if (!printedAny && keranjang != null && keranjang.Rows.Count > 0)
            {
                foreach (DataRow row in keranjang.Rows)
                {
                    string nama = row["nama"].ToString();
                    string jumlah = row["qty"].ToString();
                    decimal harga = 0m;
                    try { harga = Convert.ToDecimal(row["harga"]); } catch { harga = 0m; }

                    sb.AppendLine(string.Format("{0,-20}{1,6}{2,12}",
                        nama.Length > 20 ? nama.Substring(0, 17) + "..." : nama,
                        jumlah,
                        harga.ToString("N0")
                    ));
                }
            }

            sb.AppendLine(new string('-', 40));
            sb.AppendLine(lblTotal.Text);
            sb.AppendLine("Bayar: " + txtBayar.Text);
            sb.AppendLine(lblKembalian.Text);
            sb.AppendLine("Terima kasih!");
            return sb.ToString();
        }

        private void btnCetakStruk_Click(object sender, EventArgs e)
        {
            strukText = GenerateStrukText();
            printDocumentStruk = new PrintDocument();
            printDocumentStruk.PrintPage += PrintDocumentStruk_PrintPage;

            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Document = printDocumentStruk;
            preview.ShowDialog();
        }

        private void PrintDocumentStruk_PrintPage(object sender, PrintPageEventArgs e)
        {
            e.Graphics.DrawString(strukText, new Font("Consolas", 10), Brushes.Black, 20, 20);
        }
        private void BtnCetakStruk_Click(object sender, EventArgs e)
        {
            btnCetakStruk_Click(sender, e);
        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        private void label2_Click(object sender, EventArgs e)
        {

        }

        private void lblNamaKasir_Click(object sender, EventArgs e)
        {

        }
    }
}