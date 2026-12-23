global using static FrameCut.UiText;
using System.Globalization;
using System.IO;

namespace FrameCut;

internal static class UiText
{
    static readonly string Preference = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrameCut", "language.txt");
    static volatile bool russian;
    internal static bool Russian => russian;
    internal static CultureInfo Culture => CultureInfo.GetCultureInfo(russian ? "ru-RU" : "en-US");
    internal static IEnumerable<string> Keys => Labels.Keys;

    internal static void LoadLanguage(string? path = null)
    {
        try { russian=File.ReadAllText(path ?? Preference).Trim().Equals("ru", StringComparison.OrdinalIgnoreCase); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { russian=false; }
    }

    internal static void ChooseLanguage(bool useRussian, string? path = null)
    {
        russian=useRussian;
        path ??= Preference;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, useRussian ? "ru" : "en");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The session can still switch language in a read-only profile.
            System.Diagnostics.Debug.WriteLine(e);
        }
    }

    internal static string Tr(string key, params object[] values)
    {
        var pair=Labels[key];
        var label=russian ? pair.Ru : pair.En;
        return values.Length == 0 ? label : string.Format(Culture,label,values);
    }

    static readonly Dictionary<string,(string En,string Ru)> Labels = new()
    {
        ["Code"] = ("EN", "RU"),
        ["Language"] = ("Language", "Язык"),
        ["HelpTip"] = ("Keyboard shortcuts and tips  ·  F1", "Клавиши и подсказки  ·  F1"),
        ["OpenTip"] = ("Open video  ·  Ctrl+O", "Открыть видео  ·  Ctrl+O"),
        ["Open"] = ("Open", "Открыть"),
        ["Silent"] = ("No audio", "Без звука"),
        ["SilentTip"] = ("Save the MP4 without an audio track. Playback sound is unaffected.", "Сохранить MP4 без звуковой дорожки. Звук при просмотре не изменится."),
        ["SaveTip"] = ("Save all clips to one file  ·  Ctrl+S", "Сохранить отрезки одним файлом  ·  Ctrl+S"),
        ["Save"] = ("Save MP4", "Сохранить MP4"),
        ["Drop"] = ("Drop a video here", "Перетащите видео сюда"),
        ["Welcome"] = ("Select the parts you want to keep and save them as one video", "Выберите нужные отрезки и сохраните их одним файлом"),
        ["OpenVideo"] = ("Open video", "Открыть видео"),
        ["Space"] = ("Space", "Пробел"),
        ["Play"] = ("Play / pause", "Пуск и пауза"),
        ["Step"] = ("Frame by frame", "По кадрам"),
        ["MarkIn"] = ("Mark in", "Начало"),
        ["MarkOut"] = ("Mark out", "Конец"),
        ["PrevTip"] = ("Previous frame  ·  ←", "Предыдущий кадр  ·  ←"),
        ["PlayTip"] = ("Play or pause  ·  Space", "Пуск или пауза  ·  Пробел"),
        ["NextTip"] = ("Next frame  ·  →", "Следующий кадр  ·  →"),
        ["MuteTip"] = ("Mute or unmute playback  ·  M", "Включить или выключить звук  ·  M"),
        ["FullTip"] = ("Full screen  ·  F", "На весь экран  ·  F"),
        ["Clips"] = ("Clips", "Отрезки"),
        ["SelectClip"] = ("Select a clip", "Выделите отрезок"),
        ["SelectTip"] = ("Drag across the timeline\nor press I, then O", "Протяните мышью по кадрам\nили нажмите I, затем O"),
        ["Total"] = ("Total", "Итого"),
        ["PreviewTip"] = ("Play the selected clips in order  ·  P", "Просмотреть выбранные отрезки подряд  ·  P"),
        ["Preview"] = ("Preview clips", "Просмотр склейки"),
        ["UndoTip"] = ("Undo  ·  Ctrl+Z", "Отменить  ·  Ctrl+Z"),
        ["RedoTip"] = ("Redo  ·  Ctrl+Y", "Вернуть  ·  Ctrl+Y"),
        ["ZoomOut"] = ("Zoom out", "Отдалить"),
        ["Fit"] = ("Fit entire video", "Показать всё видео"),
        ["ZoomIn"] = ("Zoom in", "Приблизить"),
        ["InTip"] = ("Start a clip on this frame", "Начать отрезок с текущего кадра"),
        ["OutTip"] = ("End the clip just before this frame", "Добавить отрезок до текущего кадра, не включая его"),
        ["Saving"] = ("Saving…", "Сохранение…"),
        ["Cancel"] = ("Cancel", "Отменить"),
        ["SetupTitle"] = ("FrameCut components", "Компоненты FrameCut"),
        ["InstallFolder"] = ("Installation folder", "Папка установки"),
        ["ChangeFolder"] = ("Change…", "Изменить…"),
        ["DefaultFolder"] = ("Use default", "По умолчанию"),
        ["ChooseFolder"] = ("Choose a folder for FFmpeg Shared", "Выберите папку для FFmpeg Shared"),
        ["LocalFolder"] = ("Choose a folder on a local drive.", "Выберите папку на локальном диске."),
        ["FolderDenied"] = ("FrameCut cannot write to this folder. Choose a different folder.", "Нет прав на запись в эту папку. Выберите другую."),
        ["LocationTitle"] = ("FFmpeg Shared location", "Расположение FFmpeg Shared"),
        ["LocationDetail"] = ("Choose a new folder or select an existing FFmpeg 9.1 Shared installation. FrameCut will check the files before using them.", "Выберите новую папку или укажите, где уже установлен FFmpeg 9.1 Shared. FrameCut проверит файлы перед использованием."),
        ["LocalSize"] = ("Up to 235 MiB to copy   ·   No download needed", "Копирование до 235 МиБ   ·   Загрузка не требуется"),
        ["KeepOriginal"] = ("If the folder has no compatible installation, FrameCut will copy FFmpeg there. The original files will stay in place.", "Если в выбранной папке нет подходящей версии, FrameCut скопирует туда FFmpeg. Исходные файлы останутся на месте."),
        ["Apply"] = ("Apply", "Применить"),
        ["Copying"] = ("Copying FFmpeg Shared…", "Копирование FFmpeg Shared…"),
        ["SetupQuestion"] = ("Install FFmpeg Shared?", "Установить FFmpeg Shared?"),
        ["SetupDetail"] = ("Playback and export need shared libraries that standalone FFmpeg and FFprobe don’t include. Install the shared build once for this Windows account. Other versions will stay in place.", "Для просмотра и экспорта нужны общие библиотеки. В отдельной паре ffmpeg.exe и ffprobe.exe их нет. Установите сборку Shared один раз для своей учётной записи Windows. Другие версии останутся на месте."),
        ["Package"] = ("FFmpeg 9.1 Shared   ·   Gyan via GitHub or gyan.dev", "FFmpeg 9.1 Shared   ·   сборка Gyan с GitHub или gyan.dev"),
        ["Footprint"] = ("60 MiB download   ·   235 MiB installed", "Загрузка 60 МиБ   ·   на диске 235 МиБ"),
        ["SetupCheck"] = ("FrameCut will verify the download. Your videos stay on this computer.", "FrameCut проверит контрольную сумму архива. Видео останется на компьютере."),
        ["Later"] = ("Not now", "Не сейчас"),
        ["Install"] = ("Install", "Установить"),
        ["Installing"] = ("Installing FFmpeg Shared", "Установка FFmpeg Shared"),
        ["InstallFailed"] = ("Installation incomplete", "Установка не завершена"),
        ["DownloadError"] = ("Could not download the archive. Check your internet connection and try again.", "Не удалось скачать архив. Проверьте подключение к интернету и повторите попытку."),
        ["Retry"] = ("Try again", "Повторить"),
        ["Cancelling"] = ("Cancelling…", "Отмена…"),
        ["MissingTools"] = ("FFmpeg 9.1 Shared was not found.", "Не найден FFmpeg 9.1 Shared."),
        ["Https"] = ("A secure connection is required to download FFmpeg.", "Нужна защищённая ссылка для загрузки FFmpeg."),
        ["SizeError"] = ("The FFmpeg archive size does not match the expected size.", "Размер архива FFmpeg не совпал с ожидаемым."),
        ["DownloadSize"] = ("Downloading   {0:0} of 60 MiB", "Загрузка   {0:0} из 60 МиБ"),
        ["Interrupted"] = ("Download interrupted.", "Загрузка прервалась."),
        ["Mirror"] = ("Trying another download source…", "Пробуем другой источник…"),
        ["Checksum"] = ("The archive checksum did not match. Installation stopped.", "Контрольная сумма архива не совпала. Установка остановлена."),
        ["Incomplete"] = ("The FFmpeg archive is incomplete.", "Архив FFmpeg неполон."),
        ["UnpackFailed"] = ("Windows could not extract the archive. Download FFmpeg 9.1 Full Shared from gyan.dev and copy its bin folder into the folder shown above.", "Windows не удалось распаковать архив. Скачайте FFmpeg 9.1 Full Shared с gyan.dev и скопируйте папку bin в каталог, указанный выше."),
        ["Downloading"] = ("Downloading FFmpeg Shared…", "Загрузка FFmpeg Shared…"),
        ["Unpack"] = ("Verifying and unpacking the archive…", "Проверка архива и распаковка…"),
        ["TestTools"] = ("Testing both programs…", "Проверка работы обеих программ…"),
        ["RunFailed"] = ("Could not start FFmpeg or FFprobe.", "Не удалось запустить FFmpeg или FFprobe."),
        ["Conflict"] = ("A different version of {0} already exists in the folder. The existing file was left unchanged.", "В папке уже есть другая версия файла {0}. Файл сохранён без изменений."),
        ["Done"] = ("Ready", "Всё готово"),
        ["CheckFailed"] = ("Could not check FFmpeg and FFprobe.", "Не удалось проверить FFmpeg и FFprobe."),
        ["Discard"] = ("You have unsaved changes. Close this video without saving?", "Есть несохранённые изменения. Закрыть это видео без сохранения?"),
        ["VideoFiles"] = ("Video files", "Видео"),
        ["AllFiles"] = ("All files", "Все файлы"),
        ["Rate"] = ("{0:0.##} fps", "{0:0.##} кадр/с"),
        ["Slow"] = ("The video is taking too long to open.", "Файл открывается слишком долго."),
        ["PreviewFailed"] = ("Could not start the preview. Your selected clips are still in the list.", "Не удалось запустить просмотр склейки. Выделенные отрезки сохранены в списке."),
        ["PlayFailed"] = ("Could not play the file. Check its video track and format.", "Не удалось воспроизвести файл. Проверьте видеодорожку и формат."),
        ["FirstFrame"] = ("Go to the first frame you want to keep.", "Перейдите к первому нужному кадру."),
        ["EndAfter"] = ("The end must come after the start.", "Конец должен быть позже начала."),
        ["Merged"] = ("Overlapping clips were merged.", "Пересекающиеся отрезки объединены."),
        ["Previewing"] = ("Previewing clips   ·   Esc to return", "Просмотр отрезков   ·   Esc — вернуться"),
        ["MarkHint"] = ("From {0}   ·   O to finish, Esc to cancel", "С {0}   ·   O — завершить, Esc — отменить"),
        ["DragEdges"] = ("Drag the edges of a clip to adjust it", "Тяните края отрезка, чтобы изменить границы"),
        ["DragSelect"] = ("Drag across the timeline to keep part of the video", "Выделите нужную часть видео мышью на ленте"),
        ["Back"] = ("Back to video", "Вернуться к видео"),
        ["RemoveClip"] = ("Remove clip  ·  Delete", "Убрать отрезок  ·  Delete"),
        ["ClipNumber"] = ("Clip {0:00}", "Отрезок {0:00}"),
        ["ClipTip"] = ("Jump to the start. Use Shift+I or Shift+O to set either boundary at the current frame.", "Перейти к началу.  Shift+I и Shift+O меняют границы по текущему кадру."),
        ["Suffix"] = (" — edited", " — монтаж"),
        ["Mp4"] = ("MP4 video", "Видео MP4"),
        ["SaveTitle"] = ("Save clips as one video", "Сохранить отрезки одним файлом"),
        ["NameInUse"] = ("A file with this name already exists. Choose another name.", "Файл с таким именем уже есть. Выберите новое имя."),
        ["Extension"] = ("Use the .mp4 file extension.", "Используйте расширение .mp4."),
        ["SavingPercent"] = ("Saving   {0:P0}", "Сохранение   {0:P0}"),
        ["SaveError"] = ("Could not save the video.", "Не удалось сохранить видео."),
        ["Saved"] = ("Video saved\n{0}\n\nShow the file in its folder?", "Видео сохранено\n{0}\n\nПоказать файл в папке?"),
        ["StillSaving"] = ("The video is still being saved. Wait for it to finish or cancel the export.", "Сохранение ещё идёт. Дождитесь окончания или отмените его."),
        ["CantStart"] = ("Could not start {0}.", "Не удалось запустить {0}."),
        ["NotFound"] = ("File not found.", "Файл не найден."),
        ["ReadError"] = ("Could not read the video.", "Не удалось прочитать видео."),
        ["NoVideo"] = ("This file has no video track.", "В файле нет видеодорожки."),
        ["NoDuration"] = ("Could not determine the video length.", "Не удалось определить длительность видео."),
        ["WriteError"] = ("Could not write the video.", "Ошибка при записи видео."),
        ["InvalidRange"] = ("Check the start and end of each clip.", "Проверьте границы отрезков."),
        ["Protect"] = ("Choose another name to keep the original video intact.", "Выберите другое имя. Исходное видео останется без изменений."),
        ["SaveAudioError"] = ("Could not save the audio track.", "Не удалось сохранить звук."),
        ["RemoveAudioError"] = ("Could not remove the audio track.", "Не удалось убрать звуковую дорожку."),
        ["PlayerError"] = ("Could not start the video player.", "Не удалось запустить проигрыватель."),
        ["Help"] = ("Keyboard shortcuts", "Горячие клавиши"),
        ["Yes"] = ("Yes", "Да"),
        ["No"] = ("No", "Нет"),
        ["Ok"] = ("OK", "ОК"),
        ["HelpText"] = ("Drag across the timeline to keep a clip. Drag its edges to adjust it. Click or drag on the ruler to seek.\n\nSpace    Play or pause\n← / →    Step one frame    ·    Shift + arrow    Skip 5 seconds\nHome / End    Jump to the start or end of the video\n\nI    Mark the first frame to keep\nO    Mark the first frame to exclude\nShift+I / Shift+O    Adjust the start or end of the selected clip\nEsc    Clear a mark or leave preview\nDelete    Remove the selected clip\nCtrl+Z / Ctrl+Y    Undo or redo an edit\n\nMouse wheel    Zoom    ·    Shift + wheel    Scroll the timeline\nP    Preview clips    ·    F    Full screen    ·    M    Mute playback\nCtrl+O    Open video    ·    Ctrl+S    Save MP4\n\nSelect “No audio” to export without a soundtrack. Clips are saved in their original order. Overlapping clips merge automatically. The source video stays intact.", "Протяните мышью по ленте кадров, чтобы оставить отрезок. Его края можно сдвинуть. Щелчок или перетаскивание по линейке перемещает указатель.\n\nПробел    Пуск и пауза\n← / →    По одному кадру    ·    Shift + стрелка    На 5 секунд\nHome / End    Начало или конец видео\n\nI    Первый кадр отрезка\nO    Первый кадр за отрезком. В файл он не войдёт.\nShift+I / Shift+O    Изменить границу выбранного отрезка\nEsc    Снять метку или выйти из просмотра\nDelete    Удалить выбранный отрезок\nCtrl+Z / Ctrl+Y    Отменить или вернуть изменение\n\nКолесо мыши    Масштаб    ·    Shift + колесо    Прокрутка\nP    Просмотр склейки    ·    F    Весь экран    ·    M    Звук\nCtrl+O    Открыть видео    ·    Ctrl+S    Сохранить MP4\n\nГалочка «Без звука» убирает аудиодорожку при экспорте. Отрезки сохраняются в исходном порядке. Пересечения объединяются. Исходное видео остаётся без изменений."),
    };
}
