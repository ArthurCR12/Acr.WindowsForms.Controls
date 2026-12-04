using Acr.WindowsForms.Controls.Controls.Acr_Toast;

namespace AcrFormsTest
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {

        }

        private void acr_ButtonSk1_Click(object sender, EventArgs e)
        {
            Acr_ToastSk.Show("Hello, World!");
            Acr_ToastSk.Show("Hello, World!", "Titulo");
            Acr_ToastSk.Show("Hello, World!", "Titulo", ToastType.Success);
            Acr_ToastSk.Show("Hello, World!", "Titulo", ToastType.Error);
            Acr_ToastSk.Show("Hello, World!", "Titulo", ToastType.Warning);
            Acr_ToastSk.Show("Hello, World!", "Titulo", ToastType.Info, this);
        }
    }
}
