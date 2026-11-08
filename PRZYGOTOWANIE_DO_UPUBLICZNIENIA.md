# Plan Przygotowania Repozytorium QuickTools do Upublicznienia

Niniejszy dokument zawiera szczegółowy audyt, analizę opłacalności portfolio oraz krok po kroku plan techniczny przygotowania repozytorium **QuickTools** do bezpiecznego, profesjonalnego upublicznienia na platformie GitHub.

---

## 1. Raport z Audytu Repozytorium

### 1.1 Metryki i stan obecny
* **Główny stos:** .NET 10.0 (C# 12/13), Windows Presentation Foundation (WPF).
* **Zależności:** `Magick.NET-Q8-AnyCPU` (14.13.1), `PdfSharp` (6.1.1).
* **Rozmiar repozytorium na dysku:** ~92 MB (katalog roboczy) + ~33.4 MB katalog `.git`.
* **Główny winowajca rozmiaru:** `QuickTools/Resources/ffmpeg.exe` (**87.6 MB** binarka w gicie) oraz duplikat grafiki `temp/quickapp.png` (1.9 MB).
* **Liczba commitów:** 42 commity (głównie czerwiec 2026).
* **Stan kompilacji:** Sukces (`dotnet build QuickTools.slnx -m:12` przechodzi bez błędów).
* **Brakujące elementy bazowe:** Brak pliku `LICENSE`, brak testów jednostkowych, brak GitHub Actions (CI/CD), brak `CONTRIBUTING.md`.

---

## 2. Ocena Szczerości: "Czy to wygląda na 100% AI?"

**Odpowiedź krótka:** **TAK, kod nosi niemal wszystkie podręcznikowe znamiona kodu wygenerowanego przez AI.**

### Dlaczego projekt zdradza pochodzenie od LLM (Red Flags):
1. **"XAML-Avoidance Syndrome" (Całkowity brak XAML):**
   * Prawie 3600 linii kodu interfejsu użytkownika (`MainWindow.cs`, `ImageConverterView.cs`, `PdfToolsView.cs`, `CompressorView.cs`, `SettingsView.cs`) zostało napisanych w **czystym C# imperatywnie** (`new Grid()`, `new ColumnDefinition()`, `Children.Add()`, `Margin = new Thickness(...)`).
   * Doświadczony programista WPF niemal nigdy tak nie pisze – standardem jest deklaratywny XAML + ewentualny styling/DataTemplates. AI unika XAML-a, bo w jednym pliku `.cs` łatwiej mu kontrolować referencje i unikać błędów parsowania XAML w czasie wykonywania.
2. **Całkowity brak wzorca MVVM:**
   * Brak `ViewModels`, `INotifyPropertyChanged`, `ICommand` czy `CommunityToolkit.Mvvm`.
   * Stan UI jest spleciony ze sterowaniem: zdarzenia `Click += ...`, bezpośrednie mutowanie kontrolek, kolekcje w polach widoku (`List<string> _files`). W świecie .NET to natychmiastowy sygnał "początkujący lub surowy kod AI".
3. **Zaszłość w przestrzeniach nazw (`ImageConverter` vs `QuickTools`):**
   * Projekt w `.csproj` i `.slnx` nazywa się `QuickTools`, a we wszystkich 12 plikach `.cs` widnieje `namespace ImageConverter;`. AI rozpoczęło od promptu konwertera zdjęć, a następnie rozbudowywało narzędziownik bez wykonania refaktoru namespace.
4. **Skrajna dysproporcja zaawansowania (Kontrast inżynieryjny):**
   * Z jednej strony: niskopoziomowa dekompresja strumieni PDF, dekodowanie predyktora Paetha, predyktorów PNG/TIFF, unfiltering strumieni Flate i manipulacja obiektami słownika PDF.
   * Z drugiej strony: naiwny minifikator JS w `CodeCompressorEngine` oparty na prostackim wyrażeniu regularnym `StripJavaScriptComments` i `line.Trim()`, który zepsuje każdy skrypt JS zawierający stringi z `//` (np. URL-e) lub regexy!
5. **Pozostawiony kod debugowania w bibliotece:**
   * W `PdfEngine.cs` (linie 396–450) zostawiono twarde logowanie do `%LOCALAPPDATA%\QuickTools\pdf_compress_debug.log` przez `File.AppendAllText` oraz inspekcję prywatnych pól PdfSharp przez Reflection (`BindingFlags.NonPublic`).
6. **Binarka `ffmpeg.exe` (87.6 MB) w repozytorium:**
   * Wypychanie wielkich plików `.exe` jako `EmbeddedResource` do gita to typowa droga na skróty po prompcie: *"jak odpalić kompresję mp4 bez instalowania ffmpeg przez usera"*.
7. **Śmieciowe pliki po eksperymentach:**
   * Folder `temp/` z plikiem `quickapp.png` (dokładny duplikat `QuickTools/logo.png`).

---

## 3. Czy warto upubliczniać? Opłacalność i wartość do Portfolio

| Stan projektu | Wartość w Portfolio | Odbiór rekrutera / społeczności |
| :--- | :---: | :--- |
| **W stanie obecnym (As-Is)** | **3/10 (Ryzykowny)** | Rekruter techniczny .NET uzna projekt za "zrzut z chatu AI bez znajomości architektury WPF/MVVM i dobrych praktyk gita". |
| **Po wdrożeniu planu (Faza 1 + 2)** | **8.5/10 (Bardzo wysoki)** | Świetny, praktyczny projekt open-source ("Swiss Army Knife" dla Windows). Pokazuje umiejętności pracy z plikami binarnymi, formatami PDF/Office/grafiki, optymalizacją wielowątkową i CI/CD. |

### Dlaczego warto upublicznić po porządkach:
* **Realna wartość użytkowa:** Narzędzie działa offline, szybko i rozwiązuje powszechne problemy (konwersja HEIC, łączenie i obracanie PDF, usuwanie metadanych ze zdjęć i dokumentów Office).
* **Niszowa wiedza dziedzinowa:** Algorytmy kompresji i bezpośrednia manipulacja strukturą PDF wyróżniają się na tle tysięcy powtarzalnych aplikacji CRUD.
* **Nowoczesny .NET:** Wykorzystanie najnowszego .NET, `Parallel.ForEachAsync` i single-file publishing.

---

## 4. Architektura Docelowa: "Core + 2x UI" (Desktop + Web / Proxmox)

Zamiast monolitycznej aplikacji WPF lub problematycznego na telefonach .NET MAUI, najlepszym rozwiązaniem jest podział na czysty rdzeń logiczny i dwa niezależne interfejsy:

```mermaid
flowchart TD
    subgraph Core["QuickTools.Core (.NET 10 Class Library)"]
        direction TB
        IE["ImageEngine (Magick.NET)"]
        PE["PdfEngine (PDFsharp)"]
        CE["CompressionEngine (Zip, Xml, Svg)"]
        VE["VideoEngine (FFmpeg abstraction)"]
        IE ~~~ PE ~~~ CE ~~~ VE
    end

    subgraph Tests["QuickTools.Tests (xUnit)"]
        UT["Unit Tests (Parsers, PDF, SVG, Zip)"]
    end

    subgraph DesktopUI["QuickTools.Desktop (WPF)"]
        WPF["Windows Desktop App (.NET 10)"]
        EXE["Single-File Self-Contained .exe (Releases)"]
    end

    subgraph WebUI["QuickTools.Web (ASP.NET Core + Docker)"]
        API["Minimal API + Background Queue"]
        WEB["Responsive Web UI (Mobile & Desktop friendly)"]
        DOCKER["Kontener Docker na Mini PC / Proxmox"]
    end

    Tests --> Core
    DesktopUI --> Core
    WebUI --> Core
```

### Dlaczego nie .NET MAUI dla smartfonów?
* **Brak wsparcia dla procesów zewnętrznych**: `VideoCompressorEngine` opiera się na wywołaniu procesu FFmpeg, co w sandboxie systemów Android i iOS jest zabronione.
* **Problemy z bibliotekami natywnymi C++**: Magick.NET opiera się na natywnym kodzie ImageMagick, co na platformach mobilnych rodzi problemy z architekturami ARM/x86 i generuje gigantyczne paczki instalacyjne.
* **Dużo lepsza alternatywa dla telefonu**: Smartfon łączy się przez sieć lokalną (lub Cloudflare/VPN) z lekką stroną Web uruchomioną na Proxmoxie. Cała ciężka praca wykonywana jest na Mini PC, a smartfon natychmiast odbiera gotowy plik.

### Analiza obciążenia Mini PC (Proxmox):
* **PDF / SVG / Office / Minifikacja kodu**: Znikome obciążenie CPU (<5%), zużycie RAM przez kontener to zaledwie ~80–150 MB.
* **Konwersja obrazów**: Krótkotrwałe skoki CPU (2–4 sekundy), w pełni bezpieczne.
* **Kompresja wideo (FFmpeg)**: Bezpieczna dzięki passthrough GPU (Intel QuickSync / VAAPI) do kontenera lub asynchronicznej kolejce zadań (`System.Threading.Channels`) z limitem 1–2 zadań naraz.

---

## 5. Szczegółowy Plan Działań do Upublicznienia

### Faza 1: Czyszczenie Krytyczne (Must-Have przed `Public`)

#### Krok 1.1: Usunięcie `ffmpeg.exe` z repozytorium gita
* **Problem:** `ffmpeg.exe` (87.6 MB) obciąża klonowanie repozytorium i nie powinno być trzymane w VCS.
* **Działanie:**
  1. Usunąć plik `QuickTools/Resources/ffmpeg.exe`.
  2. Zaktualizować `QuickTools/QuickTools.csproj` (usunąć sekcję `EmbeddedResource Include="Resources\ffmpeg.exe"`).
  3. Przepisać `VideoCompressorEngine.cs`:
     * Silnik sprawdza czy `ffmpeg` jest w systemowym `PATH`.
     * Jeśli nie ma, sprawdza folder `%LOCALAPPDATA%\QuickTools\bin\ffmpeg.exe`.
     * Jeśli brak: aplikacja oferuje jednoklikowe pobranie oficjalnego małego buildu (np. z GitHub Release assetu lub gyan.dev) bezpośrednio z paska postępu, albo instruuje użytkownika.
  4. **Oczyszczenie historii git:** Aby repozytorium nie ważyło 33 MB na GitHubie, użyć `git-filter-repo` lub zresetować historię commitów do czystego commitu bazowego (jeśli historia nie jest krytyczna).

#### Krok 1.2: Usunięcie katalogu `temp/` i zbędnych duplikatów
* Usunąć `temp/quickapp.png` oraz cały folder `temp/`.
* Dodać `temp/` do `.gitignore`.

#### Krok 1.3: Usunięcie kodu debugowania i reflection
* W [PdfEngine.cs](file:///z:/Priv/QuickTools/QuickTools/PdfEngine.cs#L396-L450):
  * Usunąć tworzenie i zapisywanie do `pdf_compress_debug.log`.
  * Usunąć inspekcję pól prywatnych strumienia przez Reflection.
  * Zastąpić ciche `catch { }` odpowiednim raportowaniem błędów lub czystym fallbackiem.

#### Krok 1.4: Ujednolicenie przestrzeni nazw
* Przeprowadzić refaktoryzację namespace: zamienić `namespace ImageConverter;` na `namespace QuickTools;` we wszystkich plikach:
  * `Program.cs`
  * `MainWindow.cs`
  * `ImageConverterView.cs`
  * `PdfToolsView.cs`
  * `CompressorView.cs`
  * `SettingsView.cs`
  * `FileRowControls.cs`
  * `ConversionEngine.cs`
  * `ImageCompressorEngine.cs`
  * `PdfEngine.cs`
  * `VideoCompressorEngine.cs`
  * `AdditionalCompressorEngines.cs`
  * `ThemeAndLocaleManager.cs`

#### Krok 1.5: Dodanie pliku licencji (`LICENSE`)
* Projekt używa `Magick.NET` (Apache 2.0) oraz `PdfSharp` (MIT).
* Kod źródłowy QuickTools powinien otrzymać licencję **MIT** lub **Apache-2.0**.
* Należy umieścić w README / LICENSE informację o licencjach komponentów trzecich (zwłaszcza jeśli integrowany jest zewnętrznie FFmpeg – licencja LGPL/GPL).

---

### Faza 2: Jakość Techniczna i Eliminacja "AI Vibe" (Should-Have)

#### Krok 2.1: Utworzenie projektu testów jednostkowych (`QuickTools.Tests`)
Utworzenie projektu xUnit `QuickTools.Tests`:
* Testy `PdfEngine.ParsePageRange`:
  * Poprawne zakresy: `"1-3, 5, 8-10"`.
  * Błędne wejścia: pusty ciąg, spacje, ujemne wartości, zduplikowane strony.
* Testy `SvgCompressorEngine`:
  * Weryfikacja usunięcia węzłów `<metadata>` i komentarzy `<!-- -->`.
  * Upewnienie się, że geometria SVG nie uległa uszkodzeniu.
* Testy `OfficeCompressorEngine`:
  * Kompresja próbnego pliku docx/xlsx i sprawdzenie poprawności struktury zip.
* Testy `ImageCompressorEngine`:
  * Sprawdzenie reguły: jeśli skompresowany plik jest większy, zachowany zostaje oryginał.

#### Krok 2.2: Poprawa lub usunięcie ryzykownych silników minifikacji
* W `AdditionalCompressorEngines.cs` (`CodeCompressorEngine`):
  * Minifikacja JS/CSS prostym regexem niesie duże ryzyko uszkodzenia kodu użytkownika (np. usunięcie `//` wewnątrz stringów URL).
  * **Rekomendacja:** Zastąpić wyspecjalizowaną lekką biblioteką (np. `NUglify`) lub ograniczyć moduł "Code" do bezpiecznej minifikacji JSON i XML, a minifikację JS/HTML oznaczyć jako eksperymentalną.

#### Krok 2.3: Zbudowanie potoku CI/CD (`.github/workflows/ci.yml`)
* Skonfigurowanie automatycznego workflow w GitHub Actions:
  * Runner: `windows-latest`.
  * Krok 1: `dotnet restore`.
  * Krok 2: `dotnet build -c Release`.
  * Krok 3: `dotnet test`.
  * Krok 4 (opcjonalny na tagach): `dotnet publish` i dodanie `QuickTools.exe` jako assetu do GitHub Releases.

---

### Faza 3: Prezentacja i Portfolio (Professional Polish)

#### Krok 3.1: Modernizacja pliku `README.md`
* Dodanie estetycznego nagłówka z logo i badge'ami (Build status, .NET version, License, Platform: Windows).
* Wersja dwujęzyczna: domyślnie język angielski (międzynarodowe portfolio) z linkiem do sekcji / pliku w języku polskim.
* Dodanie zrzutów ekranu (UI Preview) każdego z 4 głównych modułów (Konwerter, PDF, Kompresor, Ustawienia).
* Sekcja **Architektura & Rozwiązania Inżynieryjne**:
  * Wyjaśnienie decyzji architektonicznych (dlaczego równoległe przetwarzanie `Parallel.ForEachAsync`, jak działa unikanie degradacji jakości, obsługa kolorów CMYK/RGB w PDF).
* Sekcja **Pobieranie dla Użytkowników**:
  * Link do pobrania gotowego pliku `.exe` z zakładki Releases bez konieczności kompilacji.

#### Krok 3.2: Pliki społecznościowe GitHub
* `.github/ISSUE_TEMPLATE/` (zgłaszanie błędów, propozycje funkcji).
* `CONTRIBUTING.md` (krótki przewodnik jak uruchomić i skompilować projekt).

---

## 5. Matryca Decyzyjna: Kroki Natychmiastowe

1. **Decyzja o historii Git:**
   * Czy zachowujemy 42 commity i czyścimy historię z `ffmpeg.exe` przez `git-filter-repo`?
   * Czy tworzymy świeży, czysty commit początkowy `Initial release of QuickTools v1.0`? (Drugie podejście natychmiast redukuje rozmiar gita z 33 MB do poniżej 2 MB i czyści wszelkie artefakty sesji AI).
2. **Decyzja o FFmpeg:**
   * Usunięcie 87 MB binarki i dodanie on-demand downloadera / odwołania do PATH.
3. **Wdrożenie testów i CI:**
   * Dodanie projektu testowego xUnit i workflow GitHub Actions.

