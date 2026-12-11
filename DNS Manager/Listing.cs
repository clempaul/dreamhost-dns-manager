using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;

namespace DNS_Manager
{
    public partial class Listing : Form
    {
        private sealed class DeleteSummary
        {
            internal int Deleted;
            internal readonly List<string> Errors = new List<string>();
        }

        public Listing()
        {
            InitializeComponent();
        }

        BackgroundWorker GetRecords = new BackgroundWorker();
        BackgroundWorker DeleteRecord = new BackgroundWorker();

        DreamhostAPI API;
        IEnumerable<DNSRecord> DNSRecords;

        private void Listing_Load(object sender, EventArgs e)
        {
            // Check API Key

            if (Properties.Settings.Default.APIKey == string.Empty || this.ConfiguredDomains().Length == 0)
            {
                if (new Settings().ShowDialog() != DialogResult.OK)
                {
                    Application.Exit();
                    return;
                }
            }

            this.GetRecords.DoWork += new DoWorkEventHandler(GetRecords_DoWork);
            this.GetRecords.RunWorkerCompleted += new RunWorkerCompletedEventHandler(GetRecords_RunWorkerCompleted);

            this.DeleteRecord.DoWork += new DoWorkEventHandler(DeleteRecord_DoWork);
            this.DeleteRecord.RunWorkerCompleted += new RunWorkerCompletedEventHandler(DeleteRecord_RunWorkerCompleted);
            this.DeleteRecord.WorkerReportsProgress = true;
            this.DeleteRecord.ProgressChanged += new ProgressChangedEventHandler(DeleteRecord_ProgressChanged);

            this.API = new DreamhostAPI(Properties.Settings.Default.APIKey);
            this.PopulateDomains(null);

            this.LoadRecords();
        }

        private void LoadRecords(string status = "Loading records...")
        {
            if (!this.GetRecords.IsBusy)
            {
                this.toolStripStatusLabel.Text = status;
                this.GetRecords.RunWorkerAsync();
            }
        }

        void DeleteRecord_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                MessageBox.Show(e.Error.Message + "\nRefresh the record list before trying again.", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            DeleteSummary summary = (DeleteSummary)e.Result;
            if (summary.Errors.Count == 0)
            {
                MessageBox.Show(summary.Deleted + (summary.Deleted == 1 ? " record deleted." : " records deleted."), "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.LoadRecords("Delete complete. Refreshing records...");
            }
            else
            {
                string message = "Deleted " + summary.Deleted + " record(s); " + summary.Errors.Count + " failed.\n\n" + String.Join("\n", summary.Errors);
                MessageBox.Show(message, "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.LoadRecords("Delete finished with errors. Refreshing records...");
            }
        }

        void DeleteRecord_DoWork(object sender, DoWorkEventArgs e)
        {
            var records = e.Argument as List<DNSRecord>;
            if (records == null || records.Count == 0)
            {
                throw new Exception("Invalid Argument");
            }

            BackgroundWorker worker = (BackgroundWorker)sender;
            var summary = new DeleteSummary();
            for (int i = 0; i < records.Count; i++)
            {
                DNSRecord record = records[i];
                worker.ReportProgress(0, "Deleting " + (i + 1) + " of " + records.Count + ": " + record.record);
                try
                {
                    this.API.RemoveRecord(record.zone, record,
                        message => worker.ReportProgress(0, "Record " + (i + 1) + " of " + records.Count + ": " + message), null);
                    summary.Deleted++;
                }
                catch (Exception error)
                {
                    summary.Errors.Add(record.record + ": " + error.Message);
                }
            }
            e.Result = summary;
        }

        void DeleteRecord_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            if (!this.IsDisposed && !this.Disposing)
                this.toolStripStatusLabel.Text = Convert.ToString(e.UserState);
        }

        void GetRecords_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Error == null)
            {
                this.DNSRecords = (IEnumerable<DNSRecord>)e.Result;
                string zone = this.toolStripComboBoxZones.Text;

                this.toolStripStatusLabel.Text = string.Empty;

                if (!this.toolStripComboBoxZones.Items.Contains(zone))
                    this.toolStripComboBoxZones.Text = this.ConfiguredDomains()[0];
                else
                    this.toolStripComboBoxZones.Text = zone;
                this.SetZone();
            }
            else
            {
                this.toolStripStatusLabel.Text = "Unable to load records... Please try again. (" + e.Error.Message + ")";
            }
        }

        void GetRecords_DoWork(object sender, DoWorkEventArgs e)
        {
            var records = new List<DNSRecord>();
            foreach (string domain in this.ConfiguredDomains())
                records.AddRange(this.API.ListRecords(domain));
            e.Result = records;
        }

        private void aboutToolStripMenuItem_Click(object sender, EventArgs e)
        {
            new About().ShowDialog();
        }

        private void visitWebsiteToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                System.Diagnostics.Process.Start("http://software.clempaul.me.uk/");
            }
            catch (Exception x)
            {
                MessageBox.Show(x.Message, "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void toolStripButtonSettings_Click(object sender, EventArgs e)
        {
            if (new Settings().ShowDialog() == DialogResult.OK)
            {
                this.API = new DreamhostAPI(Properties.Settings.Default.APIKey);
                this.PopulateDomains(this.toolStripComboBoxZones.Text);
                this.LoadRecords();
            }
        }

        private void toolStripButtonReload_Click(object sender, EventArgs e)
        {
            this.LoadRecords();
        }

        private void toolStripButtonSelectDomain_Click(object sender, EventArgs e)
        {
            this.SetZone();
        }

        private void toolStripButtonDelete_Click(object sender, EventArgs e)
        {
            if (this.DeleteRecord.IsBusy) return;

            List<DNSRecord> records = this.GetCheckedRecords();
            if (records.Count == 0 && this.dataGridView.SelectedRows.Count == 1)
            {
                records.Add((DNSRecord)this.dataGridView.SelectedRows[0].DataBoundItem);
            }
            if (records.Count == 0) return;

            if (records.Any(record => !record.editable))
            {
                MessageBox.Show("The selection includes records that cannot be deleted. Uncheck those records and try again.", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string prompt = records.Count == 1
                ? "Are you sure you want to delete the record for " + records[0].record + "?"
                : "Are you sure you want to delete these " + records.Count + " DNS records?";
            if (MessageBox.Show(prompt, "Dreamhost DNS Manager", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                this.toolStripStatusLabel.Text = records.Count == 1 ? "Deleting record..." : "Deleting " + records.Count + " records...";
                this.DeleteRecord.RunWorkerAsync(records);
            }
        }

        private void toolStripButtonAdd_Click(object sender, EventArgs e)
        {
            var dialog = new AddEdit(this.API, this.toolStripComboBoxZones.Text);
            dialog.BackgroundStatusChanged = message =>
            {
                if (!this.IsDisposed && !this.Disposing) this.toolStripStatusLabel.Text = message;
            };
            dialog.BackgroundOperationCompleted = (success, error) =>
            {
                if (this.IsDisposed || this.Disposing) return;
                if (success)
                    this.LoadRecords("DNS change complete. Refreshing records...");
                else
                    this.toolStripStatusLabel.Text = "DNS change failed: " + error;
            };
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                this.LoadRecords();
            }
        }

        private void toolStripButtonEdit_Click(object sender, EventArgs e)
        {
            List<DNSRecord> checkedRecords = this.GetCheckedRecords();
            if (checkedRecords.Count > 1)
            {
                MessageBox.Show("Select only one record to edit.", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (checkedRecords.Count == 1 || this.dataGridView.SelectedRows.Count == 1)
            {
                DNSRecord record = checkedRecords.Count == 1
                    ? checkedRecords[0]
                    : (DNSRecord)this.dataGridView.SelectedRows[0].DataBoundItem;

                if (!record.editable)
                {
                    MessageBox.Show("This record is not editable", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else if (!(new[] { "A", "AAAA", "CNAME", "NS", "PTR", "TXT" }).Contains(record.type))
                {
                    MessageBox.Show("Editing this record type is not supported by the current DreamHost API form.", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    var dialog = new AddEdit(this.API, record);
                    dialog.BackgroundStatusChanged = message =>
                    {
                        if (!this.IsDisposed && !this.Disposing) this.toolStripStatusLabel.Text = message;
                    };
                    dialog.BackgroundOperationCompleted = (success, error) =>
                    {
                        if (this.IsDisposed || this.Disposing) return;
                        if (success)
                            this.LoadRecords("DNS change complete. Refreshing records...");
                        else
                            this.toolStripStatusLabel.Text = "DNS change failed: " + error;
                    };
                    if (dialog.ShowDialog() == DialogResult.OK)
                    {
                        this.LoadRecords();
                    }
                }
            }
        }

        private void SetZone()
        {
            string zoneValue = this.toolStripComboBoxZones.Text ?? string.Empty;

            this.dataGridView.DataSource = (from d in this.DNSRecords
                                            where d.zone == zoneValue
                                            select d).ToList();
        }

        private List<DNSRecord> GetCheckedRecords()
        {
            return this.dataGridView.Rows.Cast<DataGridViewRow>()
                .Where(row => row.Cells["SelectRecord"].Value is bool && (bool)row.Cells["SelectRecord"].Value)
                .Select(row => (DNSRecord)row.DataBoundItem)
                .ToList();
        }

        private void dataGridView_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (this.dataGridView.IsCurrentCellDirty && this.dataGridView.CurrentCell is DataGridViewCheckBoxCell)
                this.dataGridView.CommitEdit(DataGridViewDataErrorContexts.Commit);
        }

        private void dataGridView_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            foreach (DataGridViewRow row in this.dataGridView.Rows)
            {
                DNSRecord record = row.DataBoundItem as DNSRecord;
                DataGridViewCell selectionCell = row.Cells["SelectRecord"];
                selectionCell.ReadOnly = record == null || !record.editable;
                selectionCell.Style.ForeColor = selectionCell.ReadOnly
                    ? System.Drawing.SystemColors.GrayText
                    : this.dataGridView.DefaultCellStyle.ForeColor;
                if (selectionCell.ReadOnly)
                    selectionCell.Value = null;
                else if (selectionCell.Value == null)
                    selectionCell.Value = false;
            }
        }

        private void dataGridView_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != this.dataGridView.Columns["SelectRecord"].Index)
                return;

            DNSRecord record = this.dataGridView.Rows[e.RowIndex].DataBoundItem as DNSRecord;
            if (record != null && !record.editable)
            {
                e.PaintBackground(e.CellBounds, true);
                e.Paint(e.CellBounds, DataGridViewPaintParts.Border);
                e.Handled = true;
            }
        }

        private string[] ConfiguredDomains()
        {
            string[] domains = Utilities.ParseDomains(Properties.Settings.Default.DomainList);
            if (domains.Length == 0 && !String.IsNullOrWhiteSpace(Properties.Settings.Default.Domain))
                domains = new[] { Properties.Settings.Default.Domain.Trim() };
            return domains;
        }

        private void PopulateDomains(string selectedDomain)
        {
            this.toolStripComboBoxZones.Items.Clear();
            foreach (string domain in this.ConfiguredDomains())
                this.toolStripComboBoxZones.Items.Add(domain);
            string selected = this.ConfiguredDomains().Contains(selectedDomain, StringComparer.OrdinalIgnoreCase)
                ? selectedDomain : this.ConfiguredDomains().FirstOrDefault();
            this.toolStripComboBoxZones.SelectedItem = selected;
        }
    }
}
