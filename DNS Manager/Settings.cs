using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace DNS_Manager
{
    public partial class Settings : Form
    {
        public Settings()
        {
            InitializeComponent();
        }

        // BackgroundWorker for verifying key functionality.

        private BackgroundWorker Checker = new BackgroundWorker();

        private void Settings_Load(object sender, EventArgs e)
        {
            // Enter existing key

            this.textBoxKey.Text = Properties.Settings.Default.APIKey;
            this.textBoxDomain.Text = String.IsNullOrWhiteSpace(Properties.Settings.Default.DomainList)
                ? Properties.Settings.Default.Domain
                : Properties.Settings.Default.DomainList;

            // Set up Background Worker thread

            this.Checker.DoWork += new DoWorkEventHandler(Checker_DoWork);
            this.Checker.RunWorkerCompleted += new RunWorkerCompletedEventHandler(Checker_RunWorkerCompleted);
            this.Checker.WorkerSupportsCancellation = true;
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            // Cancel background worker thread

            if (this.Checker.IsBusy)
            {
                this.Checker.CancelAsync();
            }

            // Close dialog

            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }


        private void buttonSave_Click(object sender, EventArgs e)
        {
            // If key has been entered check it in worker thread, else display error.

            string[] domains = Utilities.ParseDomains(this.textBoxDomain.Text);
            if (this.textBoxKey.Text.Trim() == string.Empty || domains.Length == 0)
            {
                MessageBox.Show("Enter a DreamHost API key and at least one domain.", "Dreamhost DNS Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                this.buttonSave.Enabled = false;
                this.labelKeyCheck.Text = "Checking key...";
                this.Checker.RunWorkerAsync(new[] { this.textBoxKey.Text.Trim(), Utilities.SerializeDomains(domains) });
            }
        }

        private void Checker_DoWork(object sender, DoWorkEventArgs e)
        {
            string[] args = (string[])e.Argument;
            string[] domains = Utilities.ParseDomains(args[1]);
            var api = new DreamhostAPI(args[0]);
            foreach (string domain in domains)
                api.ListRecords(domain);
            e.Result = domains;
        }

        void Checker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            

            // If error occurred

            if (e.Error != null)
            {
                // Ask whether to retry.

                if (MessageBox.Show(e.Error.Message, "Dreamhost DNS Manager", MessageBoxButtons.RetryCancel, MessageBoxIcon.Error) == DialogResult.Retry)
                {
                    this.Checker.RunWorkerAsync(new[] { this.textBoxKey.Text.Trim(), Utilities.SerializeDomains(Utilities.ParseDomains(this.textBoxDomain.Text)) });
                    return;
                } 
            }

            else
            {
                // Save key

                Properties.Settings.Default.APIKey = this.textBoxKey.Text.Trim();
                string[] domains = (string[])e.Result;
                Properties.Settings.Default.DomainList = Utilities.SerializeDomains(domains);
                Properties.Settings.Default.Domain = domains[0];
                Properties.Settings.Default.Save();

                // Set dialog result and return.

                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            
            this.buttonSave.Enabled = true;
            this.labelKeyCheck.Text = string.Empty;
        }




    }
}
