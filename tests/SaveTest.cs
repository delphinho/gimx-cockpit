// Reproduces: type 900 into the range box and click Save without leaving the box.
using System; using System.IO; using System.Linq; using System.Windows.Forms; using System.Reflection;
using GimxCockpit.Core; using GimxCockpit.UI;
static class SaveTest {
  static T Find<T>(Control root, Func<T, bool> pred = null) where T : Control {
    if (root is T && (pred == null || pred((T)root))) return (T)root;
    foreach (Control c in root.Controls) { var r = Find<T>(c, pred); if (r != null) return r; } return null; }
  static void Wait(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(10); } }
  [STAThread] static int Main() {
    string dir = "/tmp/savetest/config"; if (Directory.Exists("/tmp/savetest")) Directory.Delete("/tmp/savetest", true); Directory.CreateDirectory(dir);
    File.Copy("/mnt/user-data/uploads/config/Simucube3Pro_PineAppleGrips.xml", Path.Combine(dir, "P.xml"));
    var st = AppSettings.Load("/tmp/savetest/settings.txt"); st.ConfigDir = dir; st.Profile = "P.xml"; st.Save();
    var app = new AppState { Settings = st }; app.LoadProfile("P.xml");
    var form = new MainForm(app, null); form.Show(); Wait(300);
    var page = Find<ProfilePage>(form); page.Visible = true; Wait(200);
    var range = Find<NumericUpDown>(page);
    range.Focus(); Wait(100);
    // typing without leaving the field: only the text changes
    range.Text = "900"; Wait(100);
    Console.WriteLine("before save: field text " + range.Text + ", committed value " + range.Value);
    // click "Save" like the user (mouse down + up on the button)
    var save = Find<Control>(page, c => c.GetType().Name == "FlatButton" && c.Text == "Save");
    var md = typeof(Control).GetMethod("OnMouseDown", BindingFlags.NonPublic | BindingFlags.Instance);
    var mu = typeof(Control).GetMethod("OnMouseUp", BindingFlags.NonPublic | BindingFlags.Instance);
    var click = typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance);
    var args = new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0);
    md.Invoke(save, new object[] { args }); mu.Invoke(save, new object[] { args }); click.Invoke(save, new object[] { EventArgs.Empty });
    Wait(300);
    string xml = File.ReadAllText(Path.Combine(dir, "P.xml"));
    bool ok = xml.Contains("<force_feedback wheel_range=\"900\">") && !app.ProfileDirty;
    Console.WriteLine(ok ? "SAVE TEST PASSED: wheel_range=900 in the file" : "SAVE TEST FAILED");
    app.ProfileDirty = false; form.Close();
    return ok ? 0 : 1;
  }
}
