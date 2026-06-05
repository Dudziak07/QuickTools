# QuickTools - Multi-Tool Desktop Utility (.NET 10.0 WPF)

Nowoczesna, wysokowydajna aplikacja okienkowa (WPF) napisana w języku C# na platformę **.NET 10.0**. Łączy w sobie szybki, wielowątkowy konwerter obrazów oraz zaawansowane narzędzia do manipulacji plikami PDF w jednym spójnym, estetycznym interfejsie.

Aplikacja jest w pełni przystosowana do dystrybucji jako pojedynczy, niezależny plik wykonywalny (`.exe`), który działa na dowolnym komputerze z systemem Windows (od Windows 10/11) bez konieczności instalowania bibliotek .NET czy środowisk programistycznych.

---

## 🚀 Główne Funkcjonalności

### 1. Konwerter Obrazów (Image Converter)
* **Obsługa Drag & Drop**: Przeciągaj całe foldery lub grupy obrazów bezpośrednio do okna aplikacji. Foldery są przeszukiwane rekurencyjnie.
* **Szybki Silnik Wielowątkowy**: Konwersja oparta na `Parallel.ForEachAsync`, optymalnie wykorzystująca wszystkie rdzenie procesora.
* **Szeroka Kompatybilność**: Wsparcie dla formatów takich jak HEIC, WebP, PNG, JPG, BMP i TIFF za pomocą biblioteki ImageMagick.
* **Wizualny Postęp**: Podgląd rozmiarów plików, statusu konwersji oraz postępu każdego pliku w czasie rzeczywistym.

### 2. Narzędzia PDF (PDF Tools)
* **Połącz PDF (Merge PDF)**: Łączenie wielu dokumentów PDF w jeden plik z możliwością zmiany kolejności stron za pomocą wygodnych przycisków w górę/dół oraz obsługą przeciągania plików (Drag & Drop).
* **Wyodrębnij Strony (Extract Pages)**: Szybkie wycinanie określonych stron lub zakresów stron (np. `1-3, 5`) z pliku źródłowego.
* **Wstaw Stronę (Insert Page)**: Wstawianie pustej strony po określonym numerze strony (lub na samym początku).
* **Szyfruj PDF (Encrypt PDF)**: Zabezpieczanie wielu plików PDF hasłem przed nieautoryzowanym otwarciem. Zawiera wbudowany **generator bezpiecznych haseł** o zmiennej długości i konfiguracji znaków. Panel ustawień został zaprojektowany w ergonomicznym układzie (szerokość 380px), ułatwiającym obsługę.
* **Obrazy na PDF (Images to PDF)**: Tworzenie jednego, wielostronicowego pliku PDF z wybranej sekwencji obrazów, z automatycznym dopasowaniem wymiarów stron.
* **Obróć PDF (Rotate PDF)**: Obracanie stron dokumentu PDF o kąt 90°, 180° lub 270° (zgodnie z ruchem wskazówek zegara) dla wybranego zakresu lub całego dokumentu.

### 3. Kompresor Plików (File Compressor)
* **Kompresja Obrazów**: Bezstratne odchudzanie plików PNG, JPEG, WebP, BMP, TIFF. Aplikacja usuwa metadane (EXIF, IPTC, komentarze) oraz stosuje zaawansowane parametry kompresji bez utraty jakości (PNG lvl 9, JPEG Huffman + progresywność, WebP lossless).
* **Kompresja PDF**: Zmniejszanie wagi dokumentów PDF poprzez wewnętrzną optymalizację struktury oraz kompresję strumieni tekstowych i graficznych (FlateDecode).
* **Bezpieczeństwo rozmiaru**: Silnik automatycznie sprawdza, czy skompresowany plik jest mniejszy od oryginału. Jeśli nie, zachowuje oryginalny plik, gwarantując brak zwiększania wagi.
* **Drag & Drop**: Wspiera przeciąganie plików i całych folderów.

### 4. Ustawienia Aplikacji (Settings)
* **Dynamiczne Motywy**: Przełączanie między motywem **Jasnym (Light)** a **Ciemnym (Dark)** w locie, bądź automatyczne dopasowywanie do motywu systemu Windows.
* **Wielojęzyczność**: Pełne wsparcie dla języka **Polskiego** i **Angielskiego**, z możliwością automatycznego wykrywania języka systemowego.
* **Domyślny Folder Zapisu**: Możliwość zdefiniowania stałej ścieżki zapisu (np. Pulpit), która automatycznie uzupełnia pola wyjściowe w narzędziach.

---

## 🛠️ Wymagania i Kompilacja (dla Programistów)

### Wymagania wstępne:
* [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
* System operacyjny Windows (wymagane przez WPF)

### Uruchomienie w trybie developerskim:
Aby szybko uruchomić aplikację z poziomu kodu źródłowego:
```powershell
dotnet run --project QuickTools\QuickTools.csproj
```

---

## 📦 Publikacja i Dystrybucja (Deployment)

Aby wygenerować aplikację jako pojedynczy plik `.exe`, który zawiera w sobie wszystko, co niezbędne do działania, i który można przenieść na dowolny inny komputer (np. za pomocą pendrive'a), wykonaj następujące polecenie w terminalu:

```powershell
dotnet publish QuickTools\QuickTools.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

### Gdzie szukać pliku?
Po zakończeniu publikacji gotowy plik wykonywalny znajdziesz w folderze:
`QuickTools\bin\Release\net10.0-windows\win-x64\publish\QuickTools.exe`

### Jak przenieść na inny komputer?
1. Skopiuj plik `QuickTools.exe` (ma około 167 MB, ponieważ ma wbudowane całe środowisko uruchomieniowe .NET 10 oraz biblioteki do obsługi PDF/obrazów) na **pendrive**.
2. Wklej plik w dowolnym miejscu na drugim laptopie (np. na Pulpicie).
3. Kliknij dwukrotnie plik `QuickTools.exe` – aplikacja uruchomi się natychmiast, bez pytań o instalowanie .NET Framework czy innych zależności!
