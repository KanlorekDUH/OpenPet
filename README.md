# OpenPet

OpenPet to animowana postać na pulpit Windows. Astra 6 reaguje na pracę agentów
programistycznych: Codex, Claude Code, Antigravity i DeepSeek Harness.
Możesz ją przeciągać, rzucać nią i obserwować, jak wspina się po krawędziach
ekranu. Do działania bez agentów nie trzeba konfigurować integracji.

## Kompilacja

Windows 10 lub 11, .NET Framework 4.8. Uruchom w PowerShellu w katalogu repozytorium:

```powershell
.\build.cmd
.\build\OpenPet.exe
```

Skrypt korzysta z kompilatora C# dostarczanego z .NET Framework.
Arkusze animacji PNG i ikona z katalogu `src` są osadzane w programie.
Do przeniesienia aplikacji wystarczy wynikowy plik `OpenPet.exe`.

## Testy

```powershell
.\build.cmd test
```

Testy korzystają z lokalnych plików w `build` oraz oddzielnego kanału komunikacji.
Nie wymagają zalogowanych agentów.

## Integracje

Przed połączeniem agentów umieść program w docelowym folderze.
W panelu wybierz **Agenci → Połącz** przy wybranym narzędziu, sprawdź ścieżkę
i zatwierdź zmianę. Uruchom agenta ponownie. Przed przeniesieniem programu
wybierz **Agenci → Odłącz**, żeby usunąć odwołania do starej ścieżki.

## Licencja

[MIT](LICENSE-code.txt) dotyczy kodu programu i dokumentacji technicznej.
Nie obejmuje projektu postaci, grafik ani znaków towarowych.
