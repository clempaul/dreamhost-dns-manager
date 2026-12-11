using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace DNS_Manager
{
    public partial class AddEdit : Form
    {
        private BackgroundWorker AddRecord = new BackgroundWorker();
        private BackgroundWorker EditRecord = new BackgroundWorker();

        private DreamhostAPI API;
        private DNSRecord Record;
        private string Domain;
        private bool OperationAccepted;
        private bool OperationDetached;

        internal Action<string> BackgroundStatusChanged { get; set; }
        internal Action<bool, string> BackgroundOperationCompleted { get; set; }

        private bool IsEdit = false;

        internal AddEdit(DreamhostAPI API, DNSRecord Record)
            : this(API, Record.zone)
        {
            this.IsEdit = true;
            this.Record = Record;

            this.Text = "Edit Record";
            this.textBoxRecord.Text = this.Record.record;
            this.textBoxValue.Text = this.Record.value;
            this.comboBoxType.Text = this.Record.type;
            this.textBoxRecord.Enabled = false;
            this.comboBoxType.Enabled = false;

            this.EditRecord.DoWork += new DoWorkEventHandler(EditRecord_DoWork);
            this.EditRecord.RunWorkerCompleted += new RunWorkerCompletedEventHandler(EditRecord_RunWorkerCompleted);
            this.EditRecord.WorkerReportsProgress = true;
            this.EditRecord.ProgressChanged += new ProgressChangedEventHandler(Record_ProgressChanged);
        }

        internal AddEdit(DreamhostAPI API, string domain)
        {
            InitializeComponent();

            this.API = API;
            this.Domain = domain;
            this.FormClosing += new FormClosingEventHandler(AddEdit_FormClosing);

            this.AddRecord.DoWork += new DoWorkEventHandler(AddRecord_DoWork);
            this.AddRecord.RunWorkerCompleted += new RunWorkerCompletedEventHandler(AddRecord_RunWorkerCompleted);
            this.AddRecord.WorkerReportsProgress = true;
            this.AddRecord.ProgressChanged += new ProgressChangedEventHandler(Record_ProgressChanged);
        }

        void AddRecord_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (this.OperationDetached)
            {
                if (this.BackgroundOperationCompleted != null)
                    this.BackgroundOperationCompleted(e.Error == null, e.Error == null ? null : e.Error.Message);
                return;
            }

            if (e.Error == null)
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else
            {
                if (this.BackgroundOperationCompleted != null)
                    this.BackgroundOperationCompleted(false, e.Error.Message);
                MessageBox.Show(e.Error.Message, "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.OperationAccepted = false;
                this.buttonSave.Enabled = true;
                this.buttonCancel.Enabled = true;
                this.buttonCancel.Text = "Cancel";
                this.textBoxValue.Enabled = true;
                this.textBoxRecord.Enabled = true;
                this.comboBoxType.Enabled = true;
            }
        }

        void EditRecord_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (this.OperationDetached)
            {
                if (this.BackgroundOperationCompleted != null)
                    this.BackgroundOperationCompleted(e.Error == null, e.Error == null ? null : e.Error.Message);
                return;
            }

            if (e.Error == null)
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else
            {
                if (this.BackgroundOperationCompleted != null)
                    this.BackgroundOperationCompleted(false, e.Error.Message);
                MessageBox.Show(e.Error.Message, "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.OperationAccepted = false;
                this.buttonSave.Enabled = true;
                this.buttonCancel.Enabled = true;
                this.buttonCancel.Text = "Cancel";
                this.textBoxValue.Enabled = true;
            }
        }

        void AddRecord_DoWork(object sender, DoWorkEventArgs e)
        {
            BackgroundWorker worker = (BackgroundWorker)sender;
            worker.ReportProgress(0, "Sending DNS change...");
            this.API.AddRecord(this.Domain, (DNSRecord)e.Argument,
                message => worker.ReportProgress(0, message),
                () => worker.ReportProgress(1, "Accepted. Close to continue in background."));
        }

        void EditRecord_DoWork(object sender, DoWorkEventArgs e)
        {
            BackgroundWorker worker = (BackgroundWorker)sender;
            worker.ReportProgress(0, "Sending DNS change...");
            this.API.UpdateRecord(this.Domain, this.Record, (DNSRecord)e.Argument,
                message => worker.ReportProgress(0, message),
                () => worker.ReportProgress(1, "Accepted. Close to continue in background."));
        }

        void Record_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            string message = Convert.ToString(e.UserState);
            if (e.ProgressPercentage == 1)
            {
                this.OperationAccepted = true;
                this.buttonCancel.Enabled = true;
                this.buttonCancel.Text = "Close";
            }
            if (this.OperationDetached)
            {
                if (this.BackgroundStatusChanged != null) this.BackgroundStatusChanged(message);
                return;
            }
            this.labelProgress.Text = message;
        }

        void AddEdit_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!this.OperationAccepted && (this.AddRecord.IsBusy || this.EditRecord.IsBusy))
            {
                this.labelProgress.Text = "Wait for DreamHost to accept the change before closing.";
                e.Cancel = true;
            }
            else if (this.OperationAccepted)
            {
                this.OperationDetached = true;
            }
        }

        private void buttonSave_Click(object sender, EventArgs e)
        {
            if (this.textBoxRecord.Text == string.Empty)
            {
                MessageBox.Show("You must enter a record", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else if (this.comboBoxType.Text == string.Empty)
            {
                MessageBox.Show("You must select a type", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else if (this.textBoxValue.Text == string.Empty)
            {
                MessageBox.Show("You must enter a value", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                this.buttonSave.Enabled = false;
                this.buttonCancel.Enabled = false;
                this.buttonCancel.Text = "Cancel";
                this.OperationAccepted = false;
                this.labelProgress.Text = "Sending DNS change...";
                this.textBoxValue.Enabled = false;
                this.textBoxRecord.Enabled = false;
                this.comboBoxType.Enabled = false;

                if (this.IsEdit)
                {
                    this.EditRecord.RunWorkerAsync(this.BuildRecord());
                }
                else
                {
                    this.AddRecord.RunWorkerAsync(this.BuildRecord());
                }
            }

        }

        private DNSRecord BuildRecord()
        {
            return new DNSRecord
                        {
                            record = this.textBoxRecord.Text,
                            value = this.textBoxValue.Text,
                            type = this.comboBoxType.Text
                        };
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }
    }
}
