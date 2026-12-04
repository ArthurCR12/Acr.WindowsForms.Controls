

namespace AcrFormsTest
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            acr_ButtonSk1 = new Acr.WindowsForms.Controls.Controls.Acr_Button.Acr_ButtonSk();
            acr_TextBoxSk1 = new Acr.WindowsForms.Controls.Controls.Acr_TextBox.Acr_TextBoxSk();
            acr_MultiSelectSk1 = new Acr.WindowsForms.Controls.Controls.Acr_Combobox.Acr_MultiSelectSk();
            SuspendLayout();
            // 
            // acr_ButtonSk1
            // 
            acr_ButtonSk1.Font = new Font("Segoe UI", 9.5F);
            acr_ButtonSk1.Location = new Point(12, 12);
            acr_ButtonSk1.Name = "acr_ButtonSk1";
            acr_ButtonSk1.Size = new Size(120, 38);
            acr_ButtonSk1.TabIndex = 0;
            acr_ButtonSk1.Text = "acr_ButtonSk1";
            acr_ButtonSk1.Click += acr_ButtonSk1_Click;
            // 
            // acr_TextBoxSk1
            // 
            acr_TextBoxSk1.Location = new Point(12, 56);
            acr_TextBoxSk1.Name = "acr_TextBoxSk1";
            acr_TextBoxSk1.OnEnterBackColor = Color.FromArgb(233, 239, 253);
            acr_TextBoxSk1.Size = new Size(150, 30);
            acr_TextBoxSk1.TabIndex = 1;
            acr_TextBoxSk1.TabOnEnter = true;
            acr_TextBoxSk1.Text = "acr_TextBoxSk1";
            // 
            // acr_MultiSelectSk1
            // 
            acr_MultiSelectSk1.Font = new Font("Segoe UI", 9.5F);
            acr_MultiSelectSk1.Location = new Point(12, 92);
            acr_MultiSelectSk1.MinimumSize = new Size(120, 38);
            acr_MultiSelectSk1.Name = "acr_MultiSelectSk1";
            acr_MultiSelectSk1.Size = new Size(260, 42);
            acr_MultiSelectSk1.TabIndex = 2;
            acr_MultiSelectSk1.Text = "acr_MultiSelectSk1";
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(acr_MultiSelectSk1);
            Controls.Add(acr_TextBoxSk1);
            Controls.Add(acr_ButtonSk1);
            Name = "Form1";
            Text = "Form1";
            ResumeLayout(false);
        }

        #endregion

        private Acr.WindowsForms.Controls.Controls.Acr_Button.Acr_ButtonSk acr_ButtonSk1;
        private Acr.WindowsForms.Controls.Controls.Acr_TextBox.Acr_TextBoxSk acr_TextBoxSk1;
        private Acr.WindowsForms.Controls.Controls.Acr_Combobox.Acr_MultiSelectSk acr_MultiSelectSk1;
    }
}
