using System;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;
using System.Windows;

namespace Restora
{
 public partial class AuthWindow : Window
 {
  private const string ConnectionString = @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=RestoraDB;Integrated Security=True;TrustServerCertificate=True";
  public AuthWindow(){InitializeComponent();}
  private string Hash(string value){using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","");}
  private void ShowLogin_Click(object sender,RoutedEventArgs e){LoginPanel.Visibility=Visibility.Visible;RegisterPanel.Visibility=Visibility.Collapsed;}
  private void ShowRegister_Click(object sender,RoutedEventArgs e){LoginPanel.Visibility=Visibility.Collapsed;RegisterPanel.Visibility=Visibility.Visible;}
  private void Login_Click(object sender,RoutedEventArgs e)
  {
   try{using(var c=new SqlConnection(ConnectionString)) using(var cmd=new SqlCommand(@"SELECT TOP 1 UserId,FullName,RoleName FROM Users u JOIN Roles r ON r.RoleId=u.RoleId WHERE (Email=@v OR Phone=@v) AND PasswordHash=@h AND IsActive=1",c))
   {cmd.Parameters.AddWithValue("@v",LoginBox.Text.Trim());cmd.Parameters.AddWithValue("@h",Hash(PasswordBox.Password));var t=new DataTable();using(var a=new SqlDataAdapter(cmd))a.Fill(t);if(t.Rows.Count==0){MessageBox.Show("Неверный логин или пароль.");return;}
    var main=new MainWindow(Convert.ToInt32(t.Rows[0]["UserId"]),t.Rows[0]["FullName"].ToString(),t.Rows[0]["RoleName"].ToString());Application.Current.MainWindow=main;main.Show();Close();}}
   catch(Exception ex){MessageBox.Show("Не удалось выполнить вход. Проверьте подключение к БД.\n"+ex.Message);}
  }
  private void Register_Click(object sender,RoutedEventArgs e)
  {
   try{if(RegName.Text.Trim().Length<2||!RegEmail.Text.Contains("@")||RegPassword.Password.Length<6){MessageBox.Show("Укажите имя, корректный email и пароль не короче 6 символов.");return;}
    using(var c=new SqlConnection(ConnectionString))using(var cmd=new SqlCommand(@"INSERT INTO Users(RoleId,FullName,Email,Phone,PasswordHash,IsActive) VALUES((SELECT RoleId FROM Roles WHERE RoleName=N'Пользователь'),@n,@e,@p,@h,1)",c))
    {cmd.Parameters.AddWithValue("@n",RegName.Text.Trim());cmd.Parameters.AddWithValue("@e",RegEmail.Text.Trim());cmd.Parameters.AddWithValue("@p",RegPhone.Text.Trim());cmd.Parameters.AddWithValue("@h",Hash(RegPassword.Password));c.Open();cmd.ExecuteNonQuery();}
    MessageBox.Show("Регистрация выполнена. Теперь войдите в систему.");LoginBox.Text=RegEmail.Text.Trim();ShowLogin_Click(null,null);}
   catch(SqlException ex){MessageBox.Show(ex.Number==2627?"Пользователь с таким email или телефоном уже существует.":ex.Message);}catch(Exception ex){MessageBox.Show(ex.Message);}
  }
 }
}
