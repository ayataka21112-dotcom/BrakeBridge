using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace BrakeBridge
{
    /// <summary>
    /// 「このアプリについて」ダイアログ。バージョン情報・ライセンス・支援リンクなどを表示する。
    /// </summary>
    public sealed class AboutForm : Form
    {
        // Ko-fi等の支援ページを開設したら、ここにURLを設定するとダイアログにリンクが表示される。
        // 空文字のままなら支援リンクの行は表示されない。
        private const string SupportUrl = "https://ko-fi.com/takasanlife";

        // GitHubでソースを公開したら、ここにURLを設定するとダイアログにリンクが表示される。
        private const string SourceUrl = "https://github.com/ayataka21112-dotcom/BrakeBridge";

        public AboutForm()
        {
            Text = "BrakeBridgeについて";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;

            const int padding = 16;

            // 注意: Form.AutoSize=true と 子パネルの Dock=Fill を同時に使うと、
            // 「Fillは親のサイズに合わせる／親のAutoSizeは子のサイズに合わせる」で
            // 循環してしまい正しく自動サイズ計算できないため、ここでは使わない
            // （MainFormのウインドウサイズ自動調整と同じ理由）。
            // 代わりに、子パネルをDockさせずに配置し、その PreferredSize を見てから
            // 明示的に ClientSize を設定する。
            var layout = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Location = new Point(padding, padding),
            };
            Controls.Add(layout);

            string version = GetDisplayVersion();

            layout.Controls.Add(new Label
            {
                Text = "BrakeBridge",
                AutoSize = true,
                Font = new Font(Font.FontFamily, 14f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 4),
            });

            layout.Controls.Add(new Label
            {
                Text = "バージョン " + version,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12),
            });

            layout.Controls.Add(new Label
            {
                Text = "USB接続のサイドブレーキの信号を、無線Xboxコントローラーの\n" +
                       "任意のボタン/トリガーに合成して1つの仮想コントローラーとして\n" +
                       "ゲームに渡すツールです。",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12),
            });

            layout.Controls.Add(new Label
            {
                Text = "ライセンス: MIT License\n" +
                       "同梱の THIRD-PARTY-NOTICES.txt に、使用しているオープンソース\n" +
                       "ライブラリ(ViGEmBus / Nefarius.ViGEm.Client / SharpDX)の\n" +
                       "著作権表示を記載しています。",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12),
            });

            layout.Controls.Add(new Label
            {
                Text = "本アプリはMicrosoft社・Xbox、およびAssetto Corsa Rally開発元とは\n" +
                       "無関係の非公式ツールです。自己責任でご利用ください。",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Margin = new Padding(0, 0, 0, 12),
            });

            if (!string.IsNullOrEmpty(SourceUrl))
            {
                layout.Controls.Add(MakeLink("ソースコード (GitHub)", SourceUrl));
            }

            if (!string.IsNullOrEmpty(SupportUrl))
            {
                layout.Controls.Add(MakeLink("開発を支援する", SupportUrl));
            }

            layout.Controls.Add(new Label
            {
                Text = "Copyright (c) 2026 Taka",
                AutoSize = true,
                Margin = new Padding(0, 12, 0, 12),
                ForeColor = Color.DimGray,
            });

            var closeButton = new Button
            {
                Text = "閉じる",
                Width = 100,
            };
            closeButton.Click += (_, _) => Close();
            layout.Controls.Add(closeButton);

            AcceptButton = closeButton;

            Size preferred = layout.PreferredSize;
            ClientSize = new Size(preferred.Width + padding * 2, preferred.Height + padding * 2);
        }

        private static LinkLabel MakeLink(string text, string url)
        {
            var link = new LinkLabel
            {
                Text = text,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6),
            };
            link.LinkClicked += (_, _) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch
                {
                    // ブラウザを開けなくても致命的ではないため無視する
                }
            };
            return link;
        }

        private static string GetDisplayVersion()
        {
            try
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version;
                if (version != null)
                {
                    return $"{version.Major}.{version.Minor}.{version.Build}";
                }
            }
            catch
            {
                // 取得できなくても致命的ではない
            }

            return "1.0.0";
        }
    }
}
