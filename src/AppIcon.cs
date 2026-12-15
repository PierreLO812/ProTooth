// Établi — AGPL-3.0
// Icone de l'application : chargee depuis Etabli.ico a cote de l'exe
// (embarquee au moment de la compilation par /win32icon), avec repli
// systeme.
using System;
using System.Drawing;
using System.IO;

namespace Etabli
{
    public static class AppIcon
    {
        private static Icon _cached;

        public static Icon Load()
        {
            if (_cached != null) return _cached;
            try
            {
                string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppInfo.ExeName + ".ico");
                if (File.Exists(p))
                {
                    _cached = new Icon(p);
                    return _cached;
                }
            }
            catch { }
            try
            {
                _cached = SystemIcons.Application;
            }
            catch
            {
                _cached = null;
            }
            return _cached;
        }
    }
}
