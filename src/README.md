# Исходный код RinTale

Из корня репозитория запустите в PowerShell на Windows x64

```powershell
.\build.ps1
.\test.ps1
```

Нужны .NET Framework 4.8, WinForms и системный компилятор Framework64. В bin появятся RinTale.exe и RinTale-Setup.exe. Для проверки с движком передайте test.ps1 параметр -Sdk с путём к Ren’Py SDK 8.6.2. Для проверки всех демо возьмите папки Frequency и Morning из архива Windows и положите их вместе с Preflight.cmd рядом с собранным редактором.

| Область | Файлы |
|---|---|
| Оформление, адаптивные панели, стартовый экран | Visual.cs, Welcome.cs |
| Настройки, метки, импорт на сцену | Workspace.cs |
| Движение, камера, погода и экспорт ATL | Staging.cs, StageExport.cs |
| Запуск, окна, проект | Main.cs, UI.cs, Brand.cs, Core.cs |
| Сюжет и якоря | Story.cs, Graph.cs, Anchors.cs и соответствующие файлы UI |
| Импорт и рукопись | ScriptImport.cs, ImportUI.cs, Manuscript.cs |
| Экран и композиция | Designer.cs, Design.cs, LayoutUI.cs, Composition.cs |
| Предпросмотр, экспорт, сборка | Preview.cs, Export.cs, ScreenExport.cs, Release.cs |
| Установка | Setup.txt компилируется отдельно как C# |
| Проверки | Файлы Tests.cs с префиксом модуля, legacy*.vnproj, demo-tests.rpy |

render.cs.txt содержит отдельный генератор логотипа. Готовые ресурсы уже включены. RenPy-LICENSE.txt относится к Ren’Py. Отдельная лицензия на код RinTale не указана.

[На главную](../README.md)
