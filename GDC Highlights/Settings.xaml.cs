using System;
using System.Collections.Generic;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.Storage;
using Newtonsoft.Json;

namespace GDC_Highlights
{
    public sealed partial class Settings : SettingsFlyout
    {
        public static event Action<string> CanvasStyleChanged;

        public Settings()
        {
            this.InitializeComponent();

            LoadSettings();
            // Load saved style
            var savedStyle = Windows.Storage.ApplicationData.Current.LocalSettings.Values["CanvasStyle"] as string;
            if (!string.IsNullOrEmpty(savedStyle))
            {
                CanvasStyleComboBox.SelectedValue = savedStyle; // <--- robust!
            }
            var settings = Windows.Storage.ApplicationData.Current.LocalSettings;
            if (settings.Values.ContainsKey("AutoRefreshEnabled"))
                AutoRefreshToggle.IsOn = (bool)settings.Values["AutoRefreshEnabled"];
        }

        private void LoadSettings()
        {
            var settings = ApplicationData.Current.LocalSettings;

            // Load first saved feed URL into textbox
            if (settings.Values.ContainsKey("FeedUrls"))
            {
                try
                {
                    var feeds = JsonConvert.DeserializeObject<List<string>>(settings.Values["FeedUrls"].ToString());
                    if (feeds != null && feeds.Count > 0)
                    {
                        FeedUrlTextBox.Text = feeds[0]; // show the first saved feed
                    }
                }
                catch
                {
                    FeedUrlTextBox.Text = "";
                }
            }
        }

        private void AutoRefreshToggle_Toggled(object sender, RoutedEventArgs e)
        {
            bool isOn = AutoRefreshToggle.IsOn;

            // Save to LocalSettings
            var settings = Windows.Storage.ApplicationData.Current.LocalSettings;
            settings.Values["AutoRefreshEnabled"] = isOn;

            // Notify subscribers immediately
            SettingsEvents.RaiseAutoRefreshChanged(isOn);
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var settings = ApplicationData.Current.LocalSettings;

            List<string> feeds;

            try
            {
                if (settings.Values.ContainsKey("FeedUrls"))
                {
                    feeds = JsonConvert.DeserializeObject<List<string>>(settings.Values["FeedUrls"].ToString());
                }
                else
                {
                    feeds = new List<string>();
                }
            }
            catch
            {
                feeds = new List<string>();
            }

            // Always save the textbox value, even if blank
            if (feeds.Count > 0)
            {
                feeds[0] = FeedUrlTextBox.Text; // replace first feed
            }
            else
            {
                feeds.Add(FeedUrlTextBox.Text); // add new feed if list empty
            }

            settings.Values["FeedUrls"] = JsonConvert.SerializeObject(feeds);
        }

        private void CanvasStyleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo == null || combo.SelectedItem == null) return;

            var selectedItem = combo.SelectedItem as ComboBoxItem;
            if (selectedItem == null || selectedItem.Content == null) return;

            string style = selectedItem.Content.ToString();

            // Save selection
            Windows.Storage.ApplicationData.Current.LocalSettings.Values["CanvasStyle"] = style;

            // Fire event to notify listeners (e.g., MainPage)
            CanvasStyleChanged?.Invoke(style);
        }
    }
}