using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Restora
{
 public class DishDetailsWindow : Window
 {
  public DishDetailsWindow(string name,string category,string description,decimal price,int discount,decimal finalPrice)
  {
   Title="О блюде — "+name;Width=480;Height=430;MinWidth=420;MinHeight=360;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=new SolidColorBrush(Color.FromRgb(248,245,239));
   var panel=new StackPanel{Margin=new Thickness(28)};
   panel.Children.Add(new TextBlock{Text=category.ToUpper(),Foreground=new SolidColorBrush(Color.FromRgb(151,111,75)),FontSize=12,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,10)});
   panel.Children.Add(new TextBlock{Text=name,FontSize=27,FontWeight=FontWeights.Bold,Foreground=new SolidColorBrush(Color.FromRgb(39,45,40)),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,18)});
   panel.Children.Add(new TextBlock{Text="Описание",FontSize=14,FontWeight=FontWeights.SemiBold});
   panel.Children.Add(new TextBlock{Text=string.IsNullOrWhiteSpace(description)?"Описание пока не добавлено.":description,FontSize=15,TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(91,96,88)),Margin=new Thickness(0,8,0,24)});
   panel.Children.Add(new TextBlock{Text=discount>0?"Цена со скидкой: "+finalPrice.ToString("N2")+" €   (скидка "+discount+"%)":"Цена: "+price.ToString("N2")+" €",FontSize=19,FontWeight=FontWeights.Bold,Foreground=new SolidColorBrush(Color.FromRgb(121,81,59))});
   var b=new Button{Content="Закрыть",Width=120,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,28,0,0),Padding=new Thickness(12,8,12,8)};b.Click+=(s,e)=>Close();panel.Children.Add(b);Content=panel;
  }
 }
}
