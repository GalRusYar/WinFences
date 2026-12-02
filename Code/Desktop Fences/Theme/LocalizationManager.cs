using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;

namespace Desktop_Fences
{
    /// <summary>
    /// Provides Russian/English UI localization with automatic OS language detection.
    /// </summary>
    public static class LocalizationManager
    {
        public static bool IsRussian
        {
            get
            {
                string lang = SettingsManager.Language ?? "Auto";
                if (string.Equals(lang, "ru", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(lang, "Русский", StringComparison.OrdinalIgnoreCase))
                    return true;
                if (string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(lang, "English", StringComparison.OrdinalIgnoreCase))
                    return false;

                return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);
            }
        }

        private static readonly Dictionary<string, string> EnToRu = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // App & Common Buttons
            ["Desktop Fences +"] = "WinFences",
            ["Desktop Fences + Options"] = "WinFences — Настройки",
            ["WinFences Options"] = "WinFences — Настройки",
            ["About WinFences"] = "О программе WinFences",
            ["Create New Fence"] = "Создать контейнер",
            ["Options"] = "Настройки",
            ["Options..."] = "Настройки...",
            ["About..."] = "О программе...",
            ["About"] = "О программе",
            ["Save"] = "Сохранить",
            ["Cancel"] = "Отмена",
            ["Close"] = "Закрыть",
            ["Create"] = "Создать",
            ["OK"] = "ОК",
            ["Yes"] = "Да",
            ["No"] = "Нет",
            ["Delete"] = "Удалить",
            ["Remove"] = "Удалить",
            ["Edit..."] = "Изменить...",
            ["Move..."] = "Переместить...",
            ["Default"] = "По умолчанию",
            ["Exit"] = "Выход",

            // Options Tabs
            ["General"] = "Общие",
            ["Style"] = "Стиль",
            ["Shortcut Settings"] = "Настройки ярлыков",
            ["Tools"] = "Инструменты",
            ["Profiles"] = "Профили",
            ["Hotkeys"] = "Горячие клавиши",
            ["Smart Desktop"] = "Умный стол",
            ["Look Deeper"] = "Журнал и отладка",

            // Options -> General
            ["Startup"] = "Запуск",
            ["Start with Windows"] = "Запускать вместе с Windows",
            ["Selections"] = "Поведение",
            ["Single Click to Launch"] = "Запуск одним кликом",
            ["Enable Snap Near Fences"] = "Прилипание окон друг к другу",
            ["Enable Dimension Snap"] = "Выравнивание размеров",
            ["Enable Tray Icon"] = "Показывать значок в трее",
            ["Use Recycle Bin on Portal Fences 'Delete item' command"] = "Удалять файлы в Корзину в портал-контейнерах",
            ["Show 'New Fence' in Desktop Context Menu"] = "Показывать «Новый контейнер» в контекстном меню рабочего стола",
            ["Auto-Hide Fences"] = "Автоскрытие контейнеров",
            ["Auto hide fences"] = "Автоматически скрывать контейнеры",
            ["Auto hide time (sec)"] = "Время до скрытия (сек)",

            // Options -> Style & Win11 Glass
            ["Choices"] = "Параметры",
            ["Enable Portal Fences Watermark"] = "Водяной знак на портал-контейнерах",
            ["Enable Note Fences Watermark (Coming Soon)"] = "Водяной знак на заметках (скоро)",
            ["Disable Fence Scrollbars"] = "Скрыть полосы прокрутки в контейнерах",
            ["Enable Sounds"] = "Включить звуки",
            ["Windows 11 Glass & Theme"] = "Стекло Windows 11 и тема",
            ["Enable Windows 11 Glass (Acrylic / Blur)"] = "Включить стекло Windows 11 (Acrylic / Blur)",
            ["Language"] = "Язык",
            ["Theme"] = "Тема",
            ["Blur Style"] = "Стиль размытия",
            ["Glass Brightness"] = "Яркость стекла",
            ["Tint Strength"] = "Насыщенность оттенка",
            ["Dialog Glass Opacity"] = "Плотность стекла окон",
            ["Corner Radius"] = "Скругление углов",
            ["Appearance"] = "Внешний вид",
            ["Enable Chameleon Mode (Auto-match Wallpaper Color)"] = "Режим Хамелеон (цвет под обои)",
            ["Fence Tint"] = "Прозрачность контейнера",
            ["Menu Tint"] = "Прозрачность значков меню",
            ["Color"] = "Цвет",
            ["Effect"] = "Эффект",
            ["Icons"] = "Значки",
            ["Menu Icon"] = "Значок меню",
            ["Lock Icon"] = "Значок блокировки",

            // Options -> Tools & Profiles & Hotkeys & Smart Desktop & Logs
            ["Backup"] = "Резервная копия",
            ["Restore..."] = "Восстановить...",
            ["Open Backups Folder"] = "Открыть папку копий",
            ["Automatic Backup (Daily)"] = "Автобэкап (ежедневно)",
            ["Maintenance"] = "Обслуживание",
            ["Screen Bound Fences"] = "Вернуть контейнеры в экран",
            ["Reset"] = "Сброс",
            ["Profile Management"] = "Управление профилями",
            ["Enable Profile Automation"] = "Автопереключение профилей",
            ["Profile Switching"] = "Переключение профилей",
            ["Enable Profile Switching Hotkeys"] = "Горячие клавиши профилей",
            ["Utilities"] = "Утилиты",
            ["Enable Focus Fence Hotkey"] = "Горячая клавиша фокуса контейнера",
            ["Enable Spot Search Hotkey"] = "Горячая клавиша быстрого поиска",
            ["Note: Changes to Global Hotkeys require an application restart to take effect."] = "Примечание: изменения глобальных горячих клавиш вступят в силу после перезапуска.",
            ["Smart Desktop (Auto-Organize)"] = "Умный рабочий стол (Автосортировка)",
            ["Enable Auto-Organize"] = "Включить автосортировку",
            ["Show execution toast notifications"] = "Показывать уведомления о сортировке",
            ["Log"] = "Журнал",
            ["Enable logging"] = "Включить ведение журнала",
            ["Log configuration"] = "Настройка журнала",
            ["Minimum Log Level"] = "Минимальный уровень",
            ["Log Categories"] = "Категории журнала",
            ["Support the Maintenance and Enhancement of This Project by Donating"] = "Поддержать развитие и поддержку проекта",
            ["♥ Donate via PayPal"] = "♥ Поддержать через PayPal",

            // Tray Menu
            ["Show Hidden Fences"] = "Показать скрытые контейнеры",
            ["Reload All Fences"] = "Перезагрузить все контейнеры",
            ["Smart Desktop Rules..."] = "Правила умного стола...",
            ["Create New Profile..."] = "Создать новый профиль...",
            ["Manage Profiles..."] = "Управление профилями...",
            ["Reloading all fences, please wait..."] = "Перезагрузка контейнеров, подождите...",

            // Fence Context Menus
            ["New Fence"] = "Новый контейнер",
            ["New Portal Fence"] = "Новый портал-контейнер",
            ["New Note Fence"] = "Новая заметка",
            ["New Folder Fence"] = "Новая папка-контейнер",
            ["Open folder"] = "Открыть папку",
            ["Close folder"] = "Свернуть папку",
            ["Folder"] = "Папка",
            ["Empty folder"] = "Пустая папка",
            ["Lock Fence"] = "Закрепить контейнер",
            ["Enable Tabs On This Fence"] = "Включить вкладки",
            ["Delete this Fence"] = "Удалить этот контейнер",
            ["Rename Fence..."] = "Переименовать контейнер...",
            ["Rename Fence"] = "Переименовать контейнер",
            ["New name:"] = "Новое название:",
            ["Export this Fence"] = "Экспортировать контейнер",
            ["Import a Fence..."] = "Импортировать контейнер...",
            ["Restore Last Deleted Fence"] = "Восстановить последний удалённый",
            ["Hide Fence"] = "Скрыть контейнер",
            ["Peek Behind"] = "Заглянуть под контейнер",
            ["Clear Dead Shortcuts"] = "Удалить битые ярлыки",
            ["Open fence folder"] = "Открыть папку контейнера",
            ["Customize..."] = "Настроить...",
            ["Customize Fence"] = "Настройка контейнера",
            ["Copy Item"] = "Копировать элемент",
            ["Run as administrator"] = "Запуск от имени администратора",
            ["Always run as administrator"] = "Всегда запускать от администратора",
            ["Copy path"] = "Копировать путь",
            ["Folder path"] = "Путь к папке",
            ["Full path"] = "Полный путь",
            ["Open target folder..."] = "Открыть папку объекта...",
            ["Send to Desktop"] = "Отправить на рабочий стол",
            ["Run as different user..."] = "Запуск от другого пользователя...",
            ["Always run as different user..."] = "Всегда от другого пользователя...",
            ["Add New Tab"] = "Добавить вкладку",
            ["Rename Tab"] = "Переименовать вкладку",
            ["Delete Tab"] = "Удалить вкладку",
            ["Move Left"] = "Сдвинуть влево",
            ["Move Right"] = "Сдвинуть вправо",

            // Other Dialogs, Shortcut Settings, Note & Portal Menus
            ["Manage Profiles"] = "Управление профилями",
            ["Auto-Organize"] = "Автосортировка",
            ["Automation Rules"] = "Правила автоматизации",
            ["Edit Shortcut"] = "Редактировать ярлык",
            ["Focus Fence"] = "Фокус на контейнер",
            ["Choose Icon"] = "Выбор значка",
            ["Save Rules"] = "Сохранить правила",
            ["+ Add Rule"] = "+ Добавить правило",
            ["− Remove"] = "− Удалить",
            ["Enable this rule"] = "Включить это правило",
            ["Icon Size"] = "Размер значков",
            ["Icon Spacing"] = "Отступ значков",
            ["Text Color"] = "Цвет текста",
            ["Disable Text Shadow"] = "Отключить тень текста",
            ["Grayscale Icons"] = "Чёрно-белые значки",
            ["Title"] = "Заголовок",
            ["Title Size"] = "Размер заголовка",
            ["Title Color"] = "Цвет заголовка",
            ["Bold Title Text"] = "Жирный шрифт заголовка",
            ["Fence Border"] = "Рамка контейнера",
            ["Border Color"] = "Цвет рамки",
            ["Border Thickness"] = "Толщина рамки",
            ["Apply to All Fences"] = "Применить ко всем контейнерам",
            ["Text Format..."] = "Формат текста...",
            ["Copy All Text"] = "Копировать весь текст",
            ["Clear All Text"] = "Очистить весь текст",
            ["Word Wrap"] = "Перенос слов",
            ["Spell Check"] = "Проверка орфографии",
            ["Cut Item"] = "Вырезать элемент",
            ["Rename item"] = "Переименовать",
            ["Delete item"] = "Удалить элемент",
            ["Hide shortcuts and folders from Desktop when added to fence"] = "Скрывать ярлыки и папки с рабочего стола при добавлении в контейнер",
            ["View hidden shortcuts and folders"] = "Посмотреть скрытые ярлыки и папки"
        };

        public static string T(string text)
        {
            if (string.IsNullOrEmpty(text) || !IsRussian) return text;
            return EnToRu.TryGetValue(text, out string ru) ? ru : text;
        }

        public static void TranslateWindow(Window win)
        {
            if (win == null || !IsRussian) return;

            if (!string.IsNullOrEmpty(win.Title))
                win.Title = T(win.Title);

            if (win.Content is DependencyObject root)
                TranslateTree(root);
        }

        private static void TranslateTree(DependencyObject node)
        {
            if (node == null) return;

            if (node is TextBlock tb && !string.IsNullOrEmpty(tb.Text))
            {
                tb.Text = T(tb.Text);
            }
            else if (node is System.Windows.Controls.TabItem tab && tab.Header is string tabHeader)
            {
                tab.Header = T(tabHeader);
            }
            else if (node is System.Windows.Controls.GroupBox gb && gb.Header is string gbHeader)
            {
                gb.Header = T(gbHeader);
            }
            else if (node is System.Windows.Controls.MenuItem mi && mi.Header is string miHeader)
            {
                mi.Header = T(miHeader);
            }
            else if (node is ContentControl cc && cc.Content is string strContent)
            {
                cc.Content = T(strContent);
            }

            if (node is FrameworkElement fe)
            {
                if (fe.ToolTip is string tip)
                    fe.ToolTip = T(tip);
                if (fe.ContextMenu != null)
                    TranslateContextMenu(fe.ContextMenu);
            }

            foreach (object child in LogicalTreeHelper.GetChildren(node))
            {
                if (child is DependencyObject depChild)
                    TranslateTree(depChild);
            }
        }

        public static void TranslateContextMenu(System.Windows.Controls.ContextMenu menu)
        {
            if (menu == null || !IsRussian) return;
            foreach (object item in menu.Items)
            {
                if (item is System.Windows.Controls.MenuItem mi)
                {
                    if (mi.Header is string header)
                        mi.Header = T(header);
                    foreach (object sub in mi.Items)
                    {
                        if (sub is System.Windows.Controls.MenuItem subMi && subMi.Header is string subHeader)
                            subMi.Header = T(subHeader);
                    }
                }
            }
        }

        public static void TranslateToolStripItems(ToolStripItemCollection items)
        {
            if (items == null || !IsRussian) return;
            foreach (ToolStripItem item in items)
            {
                if (!string.IsNullOrEmpty(item.Text))
                    item.Text = T(item.Text);
                if (item is ToolStripMenuItem tsmi && tsmi.DropDownItems.Count > 0)
                    TranslateToolStripItems(tsmi.DropDownItems);
            }
        }
    }
}
