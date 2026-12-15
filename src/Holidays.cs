// Établi — AGPL-3.0
// Jours feries francais (calcules, aucune table) : jour de l'an, lundi de
// Paques, 1er mai, 8 mai, Ascension, lundi de Pentecote, 14 juillet,
// 15 aout, 1er novembre, 11 novembre, 25 decembre. Paques par l'algorithme
// de Meeus/Jones/Butcher (valable pour le calendrier gregorien).
using System;
using System.Collections.Generic;

namespace Etabli
{
    public static class Holidays
    {
        // Dimanche de Paques (algorithme de Meeus/Jones/Butcher).
        public static DateTime Easter(int year)
        {
            int a = year % 19;
            int b = year / 100;
            int c = year % 100;
            int d = b / 4;
            int e = b % 4;
            int f = (b + 8) / 25;
            int g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4;
            int k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31;
            int day = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(year, month, day);
        }

        // Liste des jours feries d'une annee (11 jours legaux).
        public static List<DateTime> French(int year)
        {
            DateTime easter = Easter(year);
            List<DateTime> list = new List<DateTime>();
            list.Add(new DateTime(year, 1, 1));            // jour de l'an
            list.Add(easter.AddDays(1));                   // lundi de Paques
            list.Add(new DateTime(year, 5, 1));            // 1er mai
            list.Add(new DateTime(year, 5, 8));            // 8 mai
            list.Add(easter.AddDays(39));                  // Ascension (jeudi)
            list.Add(easter.AddDays(50));                  // lundi de Pentecote
            list.Add(new DateTime(year, 7, 14));           // 14 juillet
            list.Add(new DateTime(year, 8, 15));           // 15 aout
            list.Add(new DateTime(year, 11, 1));           // 1er novembre
            list.Add(new DateTime(year, 11, 11));          // 11 novembre
            list.Add(new DateTime(year, 12, 25));          // Noel
            return list;
        }

        public static bool IsHoliday(DateTime d)
        {
            foreach (DateTime h in French(d.Year))
                if (h.Date == d.Date) return true;
            return false;
        }

        public static bool IsWorkingDay(DateTime d)
        {
            if (d.DayOfWeek == DayOfWeek.Sunday) return false;
            return !IsHoliday(d);
        }

        // Prochain jour ouvre (strictement apres la date donnee).
        public static DateTime NextWorkingDay(DateTime d)
        {
            d = d.Date.AddDays(1);
            while (!IsWorkingDay(d)) d = d.AddDays(1);
            return d;
        }

        // Ajoute 'days' jours ouvres a une date (la date de depart compte
        // pour 0 : reception + 2 jours ouvres => 2 ajouts).
        public static DateTime AddWorkingDays(DateTime start, int days)
        {
            DateTime d = start.Date;
            while (days > 0)
            {
                d = d.AddDays(1);
                if (IsWorkingDay(d)) days--;
            }
            return d;
        }

        // Prochaine occurrence d'un jour de semaine (lun..dim) a partir de
        // demain : "liv=lun" => prochain lundi.
        public static DateTime NextWeekday(DateTime from, DayOfWeek target)
        {
            DateTime d = from.Date.AddDays(1);
            while (d.DayOfWeek != target) d = d.AddDays(1);
            return d;
        }
    }
}
