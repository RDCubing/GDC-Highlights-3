using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GDC_Highlights
{
    public static class SettingsEvents
    {
        public static event Action<bool> AutoRefreshChanged;

        public static void RaiseAutoRefreshChanged(bool isEnabled)
        {
            AutoRefreshChanged?.Invoke(isEnabled);
        }
    }
}
