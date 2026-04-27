using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Web.Http;
using Newtonsoft.Json;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using System.Text.RegularExpressions;
using Windows.Web.Syndication;
using Windows.Storage;
using Windows.UI.Xaml.Media.Imaging;

// The Blank Page item template is documented at http://go.microsoft.com/fwlink/?LinkId=234238

namespace GDC_Highlights
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private Windows.UI.Xaml.DispatcherTimer autoRefreshTimer;
        private const string TILE_PLACEHOLDER =
    "ms-appdata:///local/tileimages/placeholder.png";

        public MainPage()
        {
            this.InitializeComponent();
            // Apply saved style on startup
            var savedStyle = Windows.Storage.ApplicationData.Current.LocalSettings.Values["CanvasStyle"] as string;
            if (!string.IsNullOrEmpty(savedStyle))
            {
                SetCanvasStyle(savedStyle);
            }

            // Subscribe to changes
            Settings.CanvasStyleChanged += (style) =>
            {
                // Update canvas immediately
                SetCanvasStyle(style);
            };

            // Initialize timer
            autoRefreshTimer = new Windows.UI.Xaml.DispatcherTimer();
            autoRefreshTimer.Interval = TimeSpan.FromSeconds(15);
            autoRefreshTimer.Tick += async (s, e) => { await RefreshFeedAsync(); };

            // Subscribe to toggle changes
            SettingsEvents.AutoRefreshChanged += (isEnabled) =>
            {
                if (isEnabled)
                    autoRefreshTimer.Start();
                else
                    autoRefreshTimer.Stop();
            };

            // Start timer if already enabled
            var settings = Windows.Storage.ApplicationData.Current.LocalSettings;
            if (settings.Values.ContainsKey("AutoRefreshEnabled") && (bool)settings.Values["AutoRefreshEnabled"])
            {
                autoRefreshTimer.Start();
            }
        }

        private string StripHtml(string input)
        {
            if (string.IsNullOrEmpty(input))
                return "";

            // convert <br> and </p> to newlines
            input = Regex.Replace(input, "<br ?/?>", "\n", RegexOptions.IgnoreCase);
            input = Regex.Replace(input, "</p>", "\n", RegexOptions.IgnoreCase);

            // remove all remaining tags
            string text = Regex.Replace(input, "<.*?>", string.Empty);

            // decode HTML entities
            return System.Net.WebUtility.HtmlDecode(text);
        }

        // --- Helper: truncate text safely ---
        private string TruncateText(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            return text.Length <= maxLength ? text : text.Substring(0, maxLength) + "...";
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            // Load feed on page load
            await LoadFeedAsync();
            var savedStyle = Windows.Storage.ApplicationData.Current.LocalSettings.Values["CanvasStyle"] as string;
            if (!string.IsNullOrEmpty(savedStyle))
            {
                SetCanvasStyle(savedStyle); // Apply saved style
            }
        }

        public static BitmapImage ToImageSource(string uri)
        {
            if (string.IsNullOrWhiteSpace(uri))
                uri = "ms-appdata:///local/tileimages/placeholder.png";

            return new BitmapImage(new Uri(uri));
        }

        public void UpdateLiveTileAsync(List<FeedItem> allItems)
        {
            if (allItems == null || allItems.Count == 0)
                return;

            XmlDocument wideTileXml = TileUpdateManager.GetTemplateContent(
    TileTemplateType.TileWide310x150SmallImageAndText03);

            var wideImageNodes = wideTileXml.GetElementsByTagName("image");
            var wideTextNodes = wideTileXml.GetElementsByTagName("text");

            var first = allItems[0];

            // IMAGE (required)
            if (wideImageNodes.Length > 0)
            {
                var img = (XmlElement)wideImageNodes.Item(0);

                img.SetAttribute(
                    "src",
                    !string.IsNullOrWhiteSpace(first.image)
                        ? first.image
                        : "ms-appx:///Assets/placeholder.png"
                );
            }

            // ONLY ONE TEXT NODE → CONTENT ONLY
            if (wideTextNodes.Length > 0)
            {
                var text = (XmlElement)wideTextNodes.Item(0);

                text.InnerText = TruncateText(first.content, 200);
            }

            XmlDocument mediumTileXml = TileUpdateManager.GetTemplateContent(
    TileTemplateType.TileSquare150x150PeekImageAndText04);

            var binding = (XmlElement)mediumTileXml.GetElementsByTagName("binding").Item(0);

            // 🔥 SHOW APP NAME
            binding.SetAttribute("branding", "name");

            var mediumImageNodes = mediumTileXml.GetElementsByTagName("image");
            var mediumTextNodes = mediumTileXml.GetElementsByTagName("text");

            var item = allItems[0];

            // IMAGE
            if (mediumImageNodes.Length > 0)
            {
                var img = (XmlElement)mediumImageNodes.Item(0);

                img.SetAttribute(
                    "src",
                    !string.IsNullOrWhiteSpace(item.image)
                        ? item.image
                        : "ms-appx:///Assets/Logo.scale-100.png"
                );
            }

            // TEXT
            if (mediumTextNodes.Length > 0)
            {
                var text = (XmlElement)mediumTextNodes.Item(0);
                text.InnerText = TruncateText(item.title, 40);
            }

            // --- Large tile ---
            XmlDocument largeTileXml = TileUpdateManager.GetTemplateContent(
                TileTemplateType.TileSquare310x310TextList03);

            var largeTextNodes = largeTileXml.GetElementsByTagName("text");

            for (int i = 0; i < 3; i++)
            {
                int textIndex = i * 2; // header + content
                if (textIndex < largeTextNodes.Length)
                {
                    if (i < allItems.Count)
                    {
                        largeTextNodes[textIndex].InnerText = TruncateText(allItems[i].title, 50);
                        largeTextNodes[textIndex + 1].InnerText = TruncateText(allItems[i].content, 150);
                    }
                    else
                    {
                        largeTextNodes[textIndex].InnerText = "No highlight";
                        largeTextNodes[textIndex + 1].InnerText = "";
                    }
                }
            }

            // --- Combine bindings ---
            IXmlNode visualNode = wideTileXml.GetElementsByTagName("visual").Item(0);

            visualNode.AppendChild(
                wideTileXml.ImportNode(mediumTileXml.GetElementsByTagName("binding").Item(0), true));

            visualNode.AppendChild(
                wideTileXml.ImportNode(largeTileXml.GetElementsByTagName("binding").Item(0), true));

            // --- Send tile update ---
            var updater = TileUpdateManager.CreateTileUpdaterForApplication();
            updater.EnableNotificationQueue(true);
            updater.Update(new TileNotification(wideTileXml));
        }

        // New helper method with try/catch
        private async Task LoadFeedAsync()
        {
            // --- Show loading text immediately ---
            ContentTitle.Text = "Loading...";
            ContentAuthor.Text = "";
            ContentBody.Text = "Please wait while highlights are being loaded.";

            Feed feed = null;

            // Step 2a: get user feed URL
            string userUrl = GetUserFeedUrl();

            if (!string.IsNullOrWhiteSpace(userUrl))
            {
                try
                {
                    feed = await ParseRssAsync(userUrl); // try loading RSS
                }
                catch
                {
                    feed = null; // failed, will fallback
                }
            }

            // Step 2b: fallback to JSON if RSS failed or no user URL
            if (feed == null)
            {
                feed = await GetJsonFeedAsync();
            }

            // Step 2c: bind to UI
            try
            {
                System.Diagnostics.Debug.WriteLine(feed.feed_title);
                HighlightsList.ItemsSource = null;
                HighlightsList.ItemsSource = feed.items;
                TotalHighlightsText.Text = "Total highlights: " + feed.items.Count;

                if (feed.items.Count > 0)
                {
                    HighlightsList.SelectedIndex = 0;

                    // Display first item in content area
                    var first = feed.items[0];
                    ContentTitle.Text = first.title;
                    ContentAuthor.Text = first.author;
                    ContentBody.Text = first.content;

                    UpdateLiveTileAsync(feed.items);
                }
                else
                {
                    ContentTitle.Text = "No highlights found.";
                    ContentAuthor.Text = "";
                    ContentBody.Text = "";
                }
            }
            catch (Exception ex)
            {
                ContentTitle.Text = "Failed to load feed.";
                ContentAuthor.Text = "";
                ContentBody.Text = ex.Message;
            }
        }

        private async Task<Feed> GetFeedAsync()
        {
            var baseUrl = "https://gist.githubusercontent.com/RDCubing/44671b4e680aba470e4b96cff5eb5840/raw/highlights.json";

            var url = $"{baseUrl}?t={DateTime.UtcNow.Ticks}";

            using (var client = new HttpClient())
            {
                var json = await client.GetStringAsync(new Uri(url));

                Feed feed;

                try
                {
                    feed = JsonConvert.DeserializeObject<Feed>(json);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("JSON parse error: " + ex.Message);
                    throw;
                }

                // 🔥 IMPORTANT: JSON HAS NO IMAGES → FORCE PLACEHOLDER
                if (feed?.items != null)
                {
                    foreach (var item in feed.items)
                    {
                        item.image = "ms-appx:///Assets/placeholder.png";
                    }
                }

                return feed;
            }
        }

        // ListView selection handler
        private void HighlightsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = HighlightsList.SelectedItem as FeedItem;

            if (selected != null)
            {
                ContentTitle.Text = selected.title;
                ContentAuthor.Text = selected.author;
                ContentBody.Text = selected.content;

                OpenLinkButton.IsEnabled = !string.IsNullOrEmpty(selected.link);
            }
        }

        public async Task RefreshFeedAsync()
        {
            await LoadFeedAsync();
        }

        // Refresh button click handler
        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadFeedAsync();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (PageLoadStoryboard != null)
            {
                PageLoadStoryboard.Begin();
            }
        }

        private string GetUserFeedUrl()
        {
            var settings = Windows.Storage.ApplicationData.Current.LocalSettings;

            if (settings.Values.ContainsKey("FeedUrls"))
            {
                try
                {
                    var feeds = JsonConvert.DeserializeObject<List<string>>(settings.Values["FeedUrls"].ToString());
                    if (feeds != null && feeds.Count > 0 && !string.IsNullOrWhiteSpace(feeds[0]))
                        return feeds[0];
                }
                catch
                {
                    // ignore and fallback
                }
            }

            return null;
        }

        private async Task<Feed> ParseRssAsync(string rssUrl)
        {
            var syndicationClient = new SyndicationClient();
            var uri = new Uri(rssUrl);

            SyndicationFeed syndFeed = await syndicationClient.RetrieveFeedAsync(uri);

            var items = new List<FeedItem>();

            foreach (var item in syndFeed.Items)
            {
                string content = "";
                string author = "";
                string link = "";
                string image = "";

                // LINK
                if (item.Links != null && item.Links.Count > 0)
                {
                    link = item.Links[0].Uri.ToString();
                }

                if (string.IsNullOrEmpty(link) && item.Id != null && item.Id.StartsWith("http"))
                {
                    link = item.Id;
                }

                // CONTENT
                if (item.Content != null && !string.IsNullOrEmpty(item.Content.Text))
                {
                    content = item.Content.Text;
                }
                else if (item.Summary != null)
                {
                    content = item.Summary.Text;
                }

                string rawHtml = "";

                if (item.Content != null)
                    rawHtml = item.Content.Text;
                else if (item.Summary != null)
                    rawHtml = item.Summary.Text;

                var extracted = ExtractImage(item, rawHtml);

                if (!string.IsNullOrWhiteSpace(extracted))
                {
                    var clean = CleanTileImageUrl(System.Net.WebUtility.HtmlDecode(extracted));

                    if (IsValidTileImage(clean))
                    {
                        image = clean;
                    }
                }

                // 🔥 ALWAYS fallback (critical)
                if (string.IsNullOrWhiteSpace(image))
                {
                    image = "ms-appx:///Assets/placeholder.png";
                }

                content = StripHtml(content);

                // AUTHOR
                if (item.Authors != null && item.Authors.Count > 0)
                {
                    author = item.Authors[0].Name;
                }

                author = StripHtml(author);

                // TITLE
                string title = "No title";
                if (item.Title != null && !string.IsNullOrEmpty(item.Title.Text))
                {
                    title = StripHtml(item.Title.Text);
                }
                System.Diagnostics.Debug.WriteLine("ASSIGN IMAGE: " + image);

                items.Add(new FeedItem
                {
                    title = title,
                    author = author,
                    content = content,
                    link = link,
                    image = image
                });
            }

            string feedTitle = "RSS Feed";
            if (syndFeed.Title != null && !string.IsNullOrEmpty(syndFeed.Title.Text))
            {
                feedTitle = StripHtml(syndFeed.Title.Text);
            }

            return new Feed
            {
                feed_title = feedTitle,
                items = items
            };
        }

        private async Task<Feed> GetJsonFeedAsync()
        {
            var baseUrl = "https://gist.githubusercontent.com/RDCubing/44671b4e680aba470e4b96cff5eb5840/raw/highlights.json";
            var timestamp = DateTime.UtcNow.Ticks;
            var url = $"{baseUrl}?t={timestamp}";

            using (var client = new HttpClient())
            {
                var json = await client.GetStringAsync(new Uri(url));
                Feed feed = JsonConvert.DeserializeObject<Feed>(json);
                return feed;
            }
        }

        public void SetCanvasStyle(string style)
        {
            switch (style)
            {
                case "Default":
                    PolygonTopLeft.Fill = new SolidColorBrush(Color.FromArgb(200, 45, 137, 239)); // ~80% opacity
                    PolygonMiddle.Fill = new SolidColorBrush(Color.FromArgb(150, 0, 120, 215));  // ~60% opacity
                    PolygonBottomRight.Fill = new SolidColorBrush(Color.FromArgb(180, 27, 94, 170)); // ~70% opacity
                    break;

                case "Blue Gradient":
                    PolygonTopLeft.Fill = new SolidColorBrush(Color.FromArgb(220, 0, 150, 255));
                    PolygonMiddle.Fill = new SolidColorBrush(Color.FromArgb(180, 0, 100, 200));
                    PolygonBottomRight.Fill = new SolidColorBrush(Color.FromArgb(200, 0, 50, 150));
                    break;

                case "Warm Accent":
                    PolygonTopLeft.Fill = new SolidColorBrush(Color.FromArgb(220, 255, 140, 0));
                    PolygonMiddle.Fill = new SolidColorBrush(Color.FromArgb(180, 255, 80, 0));
                    PolygonBottomRight.Fill = new SolidColorBrush(Color.FromArgb(200, 200, 50, 0));
                    break;

                case "High Contrast":
                    PolygonTopLeft.Fill = new SolidColorBrush(Colors.Black);
                    PolygonMiddle.Fill = new SolidColorBrush(Colors.Gray);
                    PolygonBottomRight.Fill = new SolidColorBrush(Colors.White);
                    break;
            }
        }

        private async void OpenLinkButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = HighlightsList.SelectedItem as FeedItem;

            if (selected != null && !string.IsNullOrEmpty(selected.link))
            {
                Uri uri;

                if (Uri.TryCreate(selected.link, UriKind.Absolute, out uri))
                {
                    await Windows.System.Launcher.LaunchUriAsync(uri);
                }
            }
        }

        private string ExtractImageFromHtml(string html)
        {
            if (string.IsNullOrEmpty(html))
                return null;

            var match = Regex.Match(
                html,
                "<img[^>]+src=[\"']([^\"']+)[\"']",
                RegexOptions.IgnoreCase);

            if (match.Success && match.Groups.Count > 1)
                return match.Groups[1].Value;

            return null;
        }

        private string ExtractImageFromRss(SyndicationItem item)
        {
            if (item.Links != null)
            {
                foreach (var link in item.Links)
                {
                    if (link.MediaType != null &&
                        link.MediaType.StartsWith("image"))
                    {
                        return link.Uri.ToString();
                    }
                }
            }

            return null;
        }

        private string ExtractImage(SyndicationItem item, string html)
        {
            if (item == null)
                return null;

            string bestImage = null;

            // 1. RSS enclosure / direct media links (highest priority)
            if (item.Links != null)
            {
                foreach (var link in item.Links)
                {
                    if (link?.Uri == null)
                        continue;

                    string url = link.Uri.ToString();
                    string lower = url.ToLowerInvariant();

                    if (lower.Contains("media") ||
                        lower.Contains("image") ||
                        lower.EndsWith(".jpg") ||
                        lower.EndsWith(".jpeg") ||
                        lower.EndsWith(".png") ||
                        lower.EndsWith(".webp"))
                    {
                        return url; // best possible match
                    }
                }
            }

            // 2. HTML image extraction (more robust than before)
            if (!string.IsNullOrEmpty(html))
            {
                // supports src, data-src, data-original
                var match = Regex.Match(
                    html,
                    "<img[^>]+(?:src|data-src|data-original)=[\"']([^\"']+)[\"']",
                    RegexOptions.IgnoreCase);

                if (match.Success)
                {
                    bestImage = match.Groups[1].Value;
                }
            }

            // 3. fallback: try first image-like URL in raw HTML text
            if (string.IsNullOrEmpty(bestImage))
            {
                var urlMatch = Regex.Match(
                    html,
                    "(https?:\\/\\/[^\\s\"']+\\.(jpg|jpeg|png|webp))",
                    RegexOptions.IgnoreCase);

                if (urlMatch.Success)
                {
                    bestImage = urlMatch.Groups[1].Value;
                }
            }

            // 🔥 FINAL CLEANUP (PUT IT HERE)
            if (string.IsNullOrWhiteSpace(bestImage))
            {
                bestImage = null; // let caller assign placeholder
            }

            return bestImage;
        }

        private async Task<StorageFolder> GetImageFolder()
        {
            return await ApplicationData.Current.LocalFolder
                .CreateFolderAsync("tileimages", CreationCollisionOption.OpenIfExists);
        }
        private string CleanTileImageUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return null;

            url = System.Net.WebUtility.HtmlDecode(url);

            // ONLY remove known tracking params, NOT everything
            // (safer than stripping all query strings)
            if (url.Contains("&amp;"))
                url = url.Replace("&amp;", "&");

            return url.Trim();
        }

        private bool IsValidTileImage(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            url = url.ToLowerInvariant();

            // allow local assets
            if (url.StartsWith("ms-appx") || url.StartsWith("ms-appdata"))
                return true;

            // must be web URL
            if (!url.StartsWith("http"))
                return false;

            // allow common tile-safe formats
            return url.Contains(".jpg") ||
                   url.Contains(".jpeg") ||
                   url.Contains(".png") ||
                   url.Contains(".webp");
        }

        private BitmapImage ToImage(string uri)
        {
            if (string.IsNullOrWhiteSpace(uri))
                uri = "ms-appx:///Assets/placeholder.png";

            return new BitmapImage(new Uri(uri));
        }
    }
    public class ImageConverter : Windows.UI.Xaml.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            string uri = value as string;

            if (string.IsNullOrWhiteSpace(uri))
                uri = "ms-appx:///Assets/placeholder.png";

            return new BitmapImage(new Uri(uri));
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }
    public class Feed
    {
        public string feed_title { get; set; }
        public List<FeedItem> items { get; set; }
    }

    public class FeedItem
    {
        public string title { get; set; }
        public string author { get; set; }
        public string content { get; set; }
        public string link { get; set; }
        public string image { get; set; }
    }
}