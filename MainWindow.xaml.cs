using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.IO;
using System.Windows.Media.Imaging;

namespace Restora
{
    public partial class MainWindow : Window
    {
        private const string ConnectionString = @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=RestoraDB;Integrated Security=True;TrustServerCertificate=True";
        private int userId;
        private string userRole = "";
        private DataTable cart = new DataTable();

        public MainWindow(int id, string fullName, string role)
        {
            InitializeComponent(); userId=id; userRole=role; UserLabel.Text=fullName+" • "+role;
            ReservationDate.SelectedDate=DateTime.Today.AddDays(1);
            for(int h=10;h<=22;h++) ReservationTime.Items.Add(h.ToString("00")+":00");
            ReservationTime.SelectedIndex=2;
            cart.Columns.Add("DishId",typeof(int)); cart.Columns.Add("Название",typeof(string));
            cart.Columns.Add("Количество",typeof(int)); cart.Columns.Add("Цена",typeof(decimal));
            ManagementTab.Visibility=(role=="Администратор"||role=="Менеджер")?Visibility.Visible:Visibility.Collapsed;
            LoadDishes(); LoadReservations(); LoadOrders_Click(null,null); LoadManage_Click(null,null);
        }

        private SqlConnection GetConnection() { return new SqlConnection(ConnectionString); }
        private DataTable Query(string sql, params SqlParameter[] p)
        {
            using (var c = GetConnection()) using (var cmd = new SqlCommand(sql, c))
            using (var a = new SqlDataAdapter(cmd))
            {
                if (p != null) cmd.Parameters.AddRange(p);
                var t = new DataTable(); a.Fill(t); return t;
            }
        }

        private void PrepareDishImages(DataTable table)
        {
            if (!table.Columns.Contains("ImagePath"))
                return;

            if (!table.Columns.Contains("ImageSource"))
                table.Columns.Add("ImageSource", typeof(object));

            foreach (DataRow row in table.Rows)
            {
                string relativePath = Convert.ToString(row["ImagePath"]);

                if (string.IsNullOrWhiteSpace(relativePath))
                    continue;

                try
                {
                    string fullPath = Path.IsPathRooted(relativePath)
                        ? relativePath
                        : Path.Combine(
                            AppDomain.CurrentDomain.BaseDirectory,
                            relativePath.Replace('\\', Path.DirectorySeparatorChar)
                                        .Replace('/', Path.DirectorySeparatorChar)
                          );

                    if (!File.Exists(fullPath))
                        continue;

                    BitmapImage bitmap = new BitmapImage();

                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                    bitmap.EndInit();
                    bitmap.Freeze();

                    row["ImageSource"] = bitmap;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        "Ошибка загрузки фотографии: " + ex.Message
                    );
                }
            }
        }

        private int Execute(string sql, params SqlParameter[] p)
        {
            using (var c = GetConnection()) using (var cmd = new SqlCommand(sql, c))
            {
                if (p != null) cmd.Parameters.AddRange(p);
                c.Open(); return cmd.ExecuteNonQuery();
            }
        }
        private SqlParameter P(string name, object value) { return new SqlParameter(name, value ?? DBNull.Value); }
        private string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }


        private void LoadDishes()
        {
            DataTable dishes = Query(@"
        SELECT
            d.DishId,
            d.DishName AS [Блюдо],
            c.CategoryName AS [Категория],
            d.Description AS [Описание],
            d.ImagePath AS [ImagePath],
            d.Price AS [Цена],
            d.DiscountPercent AS [Скидка %],
            CAST(d.Price * (1 - d.DiscountPercent / 100.0)
                AS decimal(10,2)) AS [Цена со скидкой]
        FROM Dishes d
        JOIN Categories c ON c.CategoryId = d.CategoryId
        WHERE d.IsAvailable = 1
        ORDER BY d.DishName");

            PrepareDishImages(dishes);

            DishesGrid.ItemsSource = dishes.DefaultView;

            var cats = Query(
                "SELECT CategoryId, CategoryName FROM Categories ORDER BY CategoryName"
            );

            CategoryBox.ItemsSource = cats.DefaultView;
            CategoryBox.DisplayMemberPath = "CategoryName";
            CategoryBox.SelectedValuePath = "CategoryId";

            if (CategoryBox.Items.Count > 0)
                CategoryBox.SelectedIndex = 0;
        }

        private void DishCard_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var row=DishesGrid.SelectedItem as DataRowView; if(row==null) return;
            var w=new DishDetailsWindow(row["Блюдо"].ToString(),row["Категория"].ToString(),row["Описание"].ToString(),Convert.ToDecimal(row["Цена"]),Convert.ToInt32(row["Скидка %"]),Convert.ToDecimal(row["Цена со скидкой"]));
            w.Owner=this; w.ShowDialog();
        }


        private void Search_Click(object sender, RoutedEventArgs e)
        {
            string sql = @"
        SELECT
            d.DishId,
            d.DishName AS [Блюдо],
            c.CategoryName AS [Категория],
            d.Description AS [Описание],
            d.ImagePath AS [ImagePath],
            d.Price AS [Цена],
            d.DiscountPercent AS [Скидка %],
            CAST(d.Price * (1 - d.DiscountPercent / 100.0)
                AS decimal(10,2)) AS [Цена со скидкой]
        FROM Dishes d
        JOIN Categories c ON c.CategoryId = d.CategoryId
        WHERE d.IsAvailable = 1
          AND d.DishName LIKE @s
          AND (@cat = 0 OR d.CategoryId = @cat)
        ORDER BY d.DishName";

            DataTable dishes = Query(
                sql,
                P("@s", "%" + SearchBox.Text.Trim() + "%"),
                P("@cat", CategoryBox.SelectedValue == null
                    ? 0
                    : Convert.ToInt32(CategoryBox.SelectedValue))
            );

            PrepareDishImages(dishes);

            DishesGrid.ItemsSource = dishes.DefaultView;
        }

        private void CategoryBox_SelectionChanged(object sender, SelectionChangedEventArgs e) { }
        private void AddDish_Click(object sender, RoutedEventArgs e)
        {
            if (DishesGrid.SelectedItem == null) { MessageBox.Show("Выберите блюдо."); return; }
            var row = (DataRowView)DishesGrid.SelectedItem;
            var existing = cart.Select("DishId=" + Convert.ToInt32(row["DishId"])).FirstOrDefault();
            decimal price = Convert.ToDecimal(row["Цена со скидкой"]);
            if (existing == null) cart.Rows.Add(Convert.ToInt32(row["DishId"]), row["Блюдо"].ToString(), 1, price);
            else existing["Количество"] = Convert.ToInt32(existing["Количество"]) + 1;
            MessageBox.Show("Блюдо добавлено в текущий заказ. Позже нажмите «Оформить заказ».");
        }

        private void FindTables_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int guests = int.Parse(GuestCountBox.Text);
                DateTime date = ReservationDate.SelectedDate ?? DateTime.Today.AddDays(1);
                TimeSpan time = TimeSpan.Parse(ReservationTime.SelectedItem.ToString());
                TablesBox.ItemsSource = Query(@"SELECT t.TableId, N'Столик №'+CAST(t.TableNumber AS nvarchar(10))+N' (мест: '+CAST(t.Capacity AS nvarchar(10))+N')' AS TableLabel
 FROM DiningTables t WHERE t.IsActive=1 AND t.Capacity>=@g AND NOT EXISTS
 (SELECT 1 FROM Reservations r WHERE r.TableId=t.TableId AND r.ReservationDate=@d AND r.StatusId IN (1,2)
 AND ABS(DATEDIFF(MINUTE,CAST(r.ReservationTime AS datetime),CAST(@tm AS datetime)))<120)",
                    P("@g", guests), P("@d", date.Date), P("@tm", time.ToString())).DefaultView;
                TablesBox.DisplayMemberPath = "TableLabel"; TablesBox.SelectedValuePath = "TableId";
                if (TablesBox.Items.Count == 0) MessageBox.Show("На выбранное время подходящих свободных столиков нет.");
            }
            catch (Exception ex) { MessageBox.Show("Проверьте количество гостей, дату и время. " + ex.Message); }
        }
        private void Reserve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (TablesBox.SelectedValue == null) { MessageBox.Show("Сначала найдите и выберите свободный столик."); return; }
                Execute("INSERT INTO Reservations(UserId,TableId,ReservationDate,ReservationTime,GuestCount,StatusId,Comment) VALUES(@u,@t,@d,@tm,@g,1,N'Бронирование через приложение')",
                    P("@u", userId), P("@t", TablesBox.SelectedValue), P("@d", ReservationDate.SelectedDate.Value.Date),
                    P("@tm", TimeSpan.Parse(ReservationTime.SelectedItem.ToString())), P("@g", int.Parse(GuestCountBox.Text)));
                MessageBox.Show("Заявка на бронирование создана."); LoadReservations();
            }
            catch (Exception ex) { MessageBox.Show("Не удалось создать бронирование: " + ex.Message); }
        }
        private void LoadReservations()
        {
            ReservationsGrid.ItemsSource = Query(@"SELECT r.ReservationId AS [№],t.TableNumber AS [Столик],r.ReservationDate AS [Дата],
 r.ReservationTime AS [Время],r.GuestCount AS [Гостей],s.StatusName AS [Статус]
 FROM Reservations r JOIN DiningTables t ON t.TableId=r.TableId JOIN ReservationStatuses s ON s.StatusId=r.StatusId
 WHERE r.UserId=@u ORDER BY r.ReservationDate DESC", P("@u", userId)).DefaultView;
        }
        private void Checkout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (cart.Rows.Count == 0) { MessageBox.Show("Сначала добавьте блюда из меню."); return; }
                using (var c = GetConnection())
                {
                    c.Open(); var tx = c.BeginTransaction();
                    try
                    {
                        decimal total = 0;
                        foreach (DataRow row in cart.Rows) total += Convert.ToDecimal(row["Цена"]) * Convert.ToInt32(row["Количество"]);
                        var cmd = new SqlCommand("INSERT INTO Orders(UserId,OrderDate,StatusId,TotalAmount,OrderType) VALUES(@u,GETDATE(),1,@sum,N'В зале'); SELECT SCOPE_IDENTITY();", c, tx);
                        cmd.Parameters.AddWithValue("@u", userId); cmd.Parameters.AddWithValue("@sum", total);
                        int orderId = Convert.ToInt32(cmd.ExecuteScalar());
                        foreach (DataRow r in cart.Rows)
                        {
                            var item = new SqlCommand("INSERT INTO OrderItems(OrderId,DishId,Quantity,UnitPrice) VALUES(@o,@d,@q,@p)", c, tx);
                            item.Parameters.AddWithValue("@o", orderId); item.Parameters.AddWithValue("@d", r["DishId"]);
                            item.Parameters.AddWithValue("@q", r["Количество"]); item.Parameters.AddWithValue("@p", r["Цена"]); item.ExecuteNonQuery();
                        }
                        tx.Commit(); cart.Clear(); MessageBox.Show("Заказ №" + orderId + " оформлен.");
                    }
                    catch { tx.Rollback(); throw; }
                }
                LoadOrders_Click(null, null);
            }
            catch (Exception ex) { MessageBox.Show("Ошибка оформления заказа: " + ex.Message); }
        }
        private void LoadOrders_Click(object sender, RoutedEventArgs e)
        {
            if (userId == 0) return;
            OrdersGrid.ItemsSource = Query(@"SELECT o.OrderId AS [№ заказа],o.OrderDate AS [Дата],o.TotalAmount AS [Сумма],s.StatusName AS [Статус],o.OrderType AS [Тип]
 FROM Orders o JOIN OrderStatuses s ON s.StatusId=o.StatusId WHERE o.UserId=@u ORDER BY o.OrderDate DESC", P("@u", userId)).DefaultView;
        }


        private void LoadManage_Click(object sender, RoutedEventArgs e)
        {
            if (userRole != "Администратор" && userRole != "Менеджер")
                return;

            if (ManageEntity.Items.Count == 0)
            {
                ManageEntity.Items.Add("Блюда");
                ManageEntity.Items.Add("Столики");
                ManageEntity.Items.Add("Бронирования");
                ManageEntity.Items.Add("Заказы");
                ManageEntity.SelectedIndex = 0;
            }

            string selected = ManageEntity.SelectedItem == null
                ? "Блюда"
                : ManageEntity.SelectedItem.ToString();

            string sql =
                selected == "Столики"
                ? "SELECT TableId,TableNumber,Capacity,IsActive FROM DiningTables"

                : selected == "Бронирования"
                ? "SELECT ReservationId,UserId,TableId,ReservationDate,ReservationTime,GuestCount,StatusId FROM Reservations"

                : selected == "Заказы"
                ? "SELECT OrderId,UserId,OrderDate,StatusId,TotalAmount,OrderType FROM Orders"

                : @"SELECT
                DishId,
                DishName,
                CategoryId,
                Description,
                Price,
                DiscountPercent,
                ImagePath,
                IsAvailable
            FROM Dishes";

            ManageGrid.ItemsSource = Query(sql).DefaultView;
        }

        private void ManageEntity_SelectionChanged(object sender, SelectionChangedEventArgs e) { }
        private void AddMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (userRole != "Администратор" && userRole != "Менеджер") return;
            var dlg = new DishDialog(); if (dlg.ShowDialog() == true)
            {
                try { Execute("INSERT INTO Dishes(CategoryId,DishName,Description,Price,DiscountPercent,ImagePath,IsAvailable) VALUES(@c,@n,@d,@p,@s,@img,1)",
                    P("@c", dlg.CategoryId), P("@n", dlg.DishName), P("@d", dlg.Description), P("@p", dlg.Price), P("@s", dlg.Discount), P("@img", dlg.ImagePath)); LoadDishes(); LoadManage_Click(null, null); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
            }
        }
        private void EditMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (ManageGrid.SelectedItem == null || ManageEntity.SelectedItem.ToString() != "Блюда") { MessageBox.Show("Выберите строку блюда."); return; }
            var r = (DataRowView)ManageGrid.SelectedItem;
            var dlg = new DishDialog(Convert.ToInt32(r["CategoryId"]), r["DishName"].ToString(), r["Description"].ToString(), Convert.ToDecimal(r["Price"]), Convert.ToInt32(r["DiscountPercent"]), r["ImagePath"] == DBNull.Value ? "" : r["ImagePath"].ToString());
            if (dlg.ShowDialog() == true)
            {
                Execute("UPDATE Dishes SET CategoryId=@c,DishName=@n,Description=@d,Price=@p,DiscountPercent=@s,ImagePath=@img WHERE DishId=@id",
                    P("@c", dlg.CategoryId), P("@n", dlg.DishName), P("@d", dlg.Description), P("@p", dlg.Price), P("@s", dlg.Discount), P("@img", dlg.ImagePath), P("@id", r["DishId"]));
                LoadDishes(); LoadManage_Click(null, null);
            }
        }
        private void DeleteMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (userRole != "Администратор") { MessageBox.Show("Удаление доступно только администратору."); return; }
            if (ManageGrid.SelectedItem == null || ManageEntity.SelectedItem.ToString() != "Блюда") { MessageBox.Show("Выберите блюдо."); return; }
            var r = (DataRowView)ManageGrid.SelectedItem;
            if (MessageBox.Show("Удалить выбранное блюдо?", "Подтверждение", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            try { Execute("DELETE FROM Dishes WHERE DishId=@id", P("@id", r["DishId"])); LoadDishes(); LoadManage_Click(null, null); }
            catch (SqlException) { MessageBox.Show("Нельзя удалить блюдо: оно уже входит в существующие заказы. Снимите его с публикации вместо удаления."); }
        }
    }

    public class DishDialog : Window
    {
        private TextBox name = new TextBox(), description = new TextBox(), price = new TextBox(), discount = new TextBox(), category = new TextBox();
        private TextBox imagePath = new TextBox();
        public string DishName { get { return name.Text.Trim(); } }
        public string Description { get { return description.Text.Trim(); } }
        public string ImagePath { get; private set; }
        public decimal Price { get; private set; }
        public int Discount { get; private set; }
        public int CategoryId { get; private set; }

        public DishDialog() : this(1, "", "", 0, 0, "") { }

        public DishDialog(int cat, string n, string d, decimal p, int s, string img = "")
        {
            Title = "Карточка блюда"; Width = 430; Height = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            category.Text = cat.ToString(); name.Text = n; description.Text = d; price.Text = p.ToString(); discount.Text = s.ToString();
            imagePath.Text = img; ImagePath = img;
            var panel = new StackPanel { Margin = new Thickness(18) };
            panel.Children.Add(new TextBlock { Text = "ID категории" }); panel.Children.Add(category);
            panel.Children.Add(new TextBlock { Text = "Название блюда" }); panel.Children.Add(name);
            panel.Children.Add(new TextBlock { Text = "Описание" }); panel.Children.Add(description);
            panel.Children.Add(new TextBlock { Text = "Цена" }); panel.Children.Add(price);
            panel.Children.Add(new TextBlock { Text = "Скидка, %" }); panel.Children.Add(discount);
            panel.Children.Add(new TextBlock { Text = "Изображение блюда", Margin = new Thickness(0,10,0,2) });
            var imageRow = new DockPanel();
            var choose = new Button { Content = "Выбрать фото..." };
            choose.Click += (s2, e) =>
            {
                var dlg = new OpenFileDialog();
                dlg.Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp";
                if (dlg.ShowDialog() == true)
                {
                    string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProductImages");
                    Directory.CreateDirectory(folder);
                    string fileName = Guid.NewGuid().ToString("N") + Path.GetExtension(dlg.FileName);
                    string destination = Path.Combine(folder, fileName);
                    File.Copy(dlg.FileName, destination, true);
                    ImagePath = Path.Combine("ProductImages", fileName);
                    imagePath.Text = ImagePath;
                }
            };
            imageRow.Children.Add(choose); panel.Children.Add(imageRow); panel.Children.Add(imagePath);
            panel.Children.Add(new TextBlock { Text = "Фото копируется в папку ProductImages.", Foreground = System.Windows.Media.Brushes.Gray, FontSize = 11 });
            var b = new Button { Content = "Сохранить", Margin = new Thickness(0,18,0,0) };
            b.Click += (s2, e) =>
            {
                int c, ds; decimal pr;
                if (!int.TryParse(category.Text, out c) || !decimal.TryParse(price.Text, out pr) || !int.TryParse(discount.Text, out ds) ||
                    string.IsNullOrWhiteSpace(name.Text) || pr < 0 || ds < 0 || ds > 100)
                { MessageBox.Show("Проверьте введённые данные."); return; }
                CategoryId = c; Price = pr; Discount = ds; DialogResult = true;
            };
            panel.Children.Add(b); Content = panel;
        }
    }
}
