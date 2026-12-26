using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Diagnostics;
using System.Reflection;
using Forms=System.Windows.Forms;
[assembly:AssemblyTitle("Кузя • Новый год — патчер")]
[assembly:AssemblyProduct("Hugo New Year • Windows 11 Community Patch")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyFileVersion("1.0.0.0")]

namespace HugoPatch {
internal class App {
    Window win;
    TextBlock name,note,status;
    TextBox folder;
    Button install;
    string image="",result;
    CancellationTokenSource job;
    T Find<T>(string id) where T:class {return (T)win.FindName(id);}
    void Show(string id,bool value){Find<FrameworkElement>(id).Visibility=value?Visibility.Visible:Visibility.Collapsed;}
    void Message(string text,bool error){
        status.Text=text;
        status.ToolTip=text;
        status.Foreground=error?Brushes.Firebrick:Brushes.DarkSlateGray;
    }
    void SetImage(string path){
        try {
            var f=new FileInfo(path);
            if(!f.Exists)throw new IOException("Файл не найден. Выберите образ диска.");
            image=f.FullName;name.Text=f.Name;note.Text=f.DirectoryName;name.ToolTip=note.ToolTip=image;
            if(f.Length!=Installer.DiscSize)Message("Размер не совпал. Нужен оригинальный IMG размером 462 200 928 байт.",true);
            else Message("Перед установкой проверим контрольную сумму образа.",false);
        } catch(Exception ex){image=""; name.Text="Выберите образ диска";note.Text="HUGO-New Year.img";Message(ex.Message,true);}
    }
    void Browse(){
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="Образ оригинального диска",Filter="Образ CD (*.img;*.bin)|*.img;*.bin|Все файлы|*.*",CheckFileExists=true};
        if(dialog.ShowDialog(win)==true)SetImage(dialog.FileName);
    }
    void Target(){
        using(var dialog=new Forms.FolderBrowserDialog()){
            dialog.Description="Выберите, где создать папку HugoNY";
            dialog.ShowNewFolderButton=true;
            if(dialog.ShowDialog()==Forms.DialogResult.OK)folder.Text=Next(dialog.SelectedPath);
        }
    }
    static string Next(string parent){
        string path=Path.Combine(parent,"HugoNY");
        for(int i=2;Directory.Exists(path)||File.Exists(path);i++)path=Path.Combine(parent,"HugoNY-"+i);
        return path;
    }
    void Busy(bool busy){
        Find<StackPanel>("Fields").IsEnabled=!busy;
        win.AllowDrop=!busy;
        Show("Cancel",busy);Show("Progress",busy);Show("Hint",!busy);
        install.IsEnabled=!busy;
        install.Content=busy?"Установка…":"Установить игру";
        Find<ProgressBar>("Progress").Value=0;
    }
    void Cancel(){
        if(job!=null){
            job.Cancel();
            Message("Отменяем установку…",false);
        }
    }
    void Open(bool play){
        try {
            var start=new ProcessStartInfo(play?Path.Combine(result,Installer.Launcher):result);
            start.WorkingDirectory=result;start.UseShellExecute=!play;
            Process.Start(start);
            if(play)win.Close();
        }catch(Exception e){Message(e.Message,true);}
    }
    async void Run(){
        if(job!=null)return;
        if(result!=null){Open(true);return;}
        if(image==""){Browse();if(image=="")return;}
        var dest=folder.Text;
        var source=image;
        var shortcut=Find<CheckBox>("Link").IsChecked==true;
        job=new CancellationTokenSource();
        var token=job.Token;
        Busy(true);
        try {
            result=await Task.Run(()=>Installer.Install(source,dest,(n,t)=>{
                win.Dispatcher.Invoke(new Action(()=>{
                    Find<ProgressBar>("Progress").Value=n;
                    Message(t+"   "+n+" %",false);
                }));
            },token));
        }catch(OperationCanceledException){Message("Установка отменена.",false);}
        catch(Exception ex){Message(Explain(ex),true);}
        finally{job.Dispose();job=null;Busy(false);}
        if(result==null)return;
        win.AllowDrop=false;
        Show("Fields",false);Show("Success",true);Show("Hint",false);Show("OpenFolder",true);
        install.Content="Запустить игру";
        Find<TextBlock>("Result").Text=result;
        if(shortcut){
            try{Find<TextBlock>("ShortcutStatus").Text="На рабочем столе создан ярлык «"+Path.GetFileNameWithoutExtension(Installer.Shortcut(result))+"».";}
            catch(Exception){Find<TextBlock>("ShortcutStatus").Text="Ярлык не создан. Запускайте игру из папки установки.";}
        }
        Message("Проверены образ диска и все 22 файла игры.",false);
    }
    static string Explain(Exception e){
        if(e is UnauthorizedAccessException)return "Нет доступа к файлу или папке. Выберите папку в своём профиле.";
        if(e is FileNotFoundException)return "Файл не найден. Повторно выберите образ диска.";
        if(e is PathTooLongException)return "Укажите более короткий путь к игре.";
        return e.Message;
    }
    void Start(string[] args){
        var application=new Application();
        using(var markup=Installer.Asset("window"))win=(Window)XamlReader.Load(markup);
        win.MaxHeight=SystemParameters.WorkArea.Height;
        name=Find<TextBlock>("FileName");note=Find<TextBlock>("FileNote");status=Find<TextBlock>("Status");
        folder=Find<TextBox>("Folder");install=Find<Button>("Install");
        folder.Text=Next(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Games"));
        Find<Button>("Browse").Click+=delegate{Browse();};
        Find<Button>("Choose").Click+=delegate{Target();};
        Find<Button>("Cancel").Click+=delegate{Cancel();};
        Find<Button>("OpenFolder").Click+=delegate{Open(false);};
        install.Click+=delegate{Run();};
        win.Closing+=(s,e)=>{if(job!=null){e.Cancel=true;Cancel();}};
        win.PreviewDragOver+=(s,e)=>{
            e.Effects=job==null && result==null && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
            e.Handled=true;
        };
        win.PreviewDrop+=(s,e)=>{
            e.Handled=true;
            if(job!=null||result!=null)return;
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files!=null && files.Length==1)SetImage(files[0]);
            else Message("Перетащите один IMG-файл.",true);
        };
        if(args.Length>0)SetImage(args[0]);
        else foreach(string dir in new[]{AppDomain.CurrentDomain.BaseDirectory,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")}){
            string path=Path.Combine(dir,"HUGO-New Year.img");
            if(File.Exists(path)){SetImage(path);break;}
        }
        application.Run(win);
    }
    [STAThread]
    static int Main(string[] args){
        if(args.Length>0 && args[0]=="--install"){
            if(args.Length!=3)return 2;
            try{
                Installer.Install(args[1],args[2],delegate(int n,string t){},CancellationToken.None);
                return 0;
            }catch(Exception ex){Console.Error.WriteLine(Explain(ex));return (ex is InvalidDataException)?3:4;}
        }
        try{new App().Start(args);return 0;}
        catch(Exception e){MessageBox.Show(Explain(e),"Кузя • Новый год",MessageBoxButton.OK,MessageBoxImage.Warning);return 1;}
    }
}
}
