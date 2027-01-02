# Flags enum: сравнение подходов

2026-09-23. Режимы, ввод и вывод строковых списков согласованы.
Реализация впереди. Канонический контракт и примеры —
[Flags в основном дизайне](ENUM_MAPPING_DESIGN.md#flags); здесь источники и причины выбора.

Проверены документация, исходники и тесты, без сравнительного запуска библиотек.
Дополнительные примеры — вывод из кода. Commits мапперов совпадают с
[числовым исследованием](ENUM_MAPPING_NUMERIC_RESEARCH.md); Enums.NET проверен на
`bdf10cebfa44727abe3dda63218e5410d8034263`. Ветки не приравниваются к NuGet-релизам.

## Как работают мапперы

Сравниваются разные enum-типы; identity E → E не доказывает корректность flags-конвенции.

| Инструмент | Flags-поведение | Ограничение |
|---|---|---|
| Mapperly | ByValue переносит число; ByValueCheckDefined проверяет разрешённые destination-биты; ByName строит switch объявленных значений | Value overrides и ByName не применяются независимо к каждому биту произвольной комбинации |
| Mapster | Default numeric cast; ByName форматирует source в строку и разбирает её, включая списки flags | Неназванная маска может пройти числом даже под ByName; composites влияют на представление |
| AutoMapper, встроенный | ToString → ignore-case Enum.TryParse → numeric cast; строковые списки объединяются | Это не независимый перевод каждого бита по пользовательским overrides; отсутствие имени не запрещает перенос числа |
| AutoMapper.Extensions.EnumMapping | Таблица объявлений и MapValue overrides; lookup всей маски | Read и Write сами не создают соответствие неназванному Read\|Write; без ключа — исключение |

Первичные источники: [Mapperly builder](https://github.com/riok/mapperly/blob/f87d48b12a6010a224ca26ad112fb48c07cd6d5d/src/Riok.Mapperly/Descriptors/MappingBuilders/EnumToEnumMappingBuilder.cs),
[ByName](https://github.com/riok/mapperly/blob/f87d48b12a6010a224ca26ad112fb48c07cd6d5d/src/Riok.Mapperly/Descriptors/Mappings/Enums/EnumNameMapping.cs),
[Mapster adapter](https://github.com/MapsterMapper/Mapster/blob/cbc1e5f04e6e003744b04f83d4705670a85e459b/src/Mapster/Adapters/EnumAdapter.cs),
[AutoMapper mapper](https://github.com/LuckyPennySoftware/AutoMapper/blob/6e8697bc44f02fb54ef6a556a7d134e63485299e/src/AutoMapper/Mappers/EnumToEnumMapper.cs),
[extension table builder](https://github.com/AutoMapper/AutoMapper.Extensions.EnumMapping/blob/6c273e228373afa03fd70c0c099686006d6f47d8/src/AutoMapper.Extensions.EnumMapping/Internal/EnumMappingFeature.cs),
[extension lookup](https://github.com/AutoMapper/AutoMapper.Extensions.EnumMapping/blob/6c273e228373afa03fd70c0c099686006d6f47d8/src/AutoMapper.Extensions.EnumMapping/Internal/CustomMapExpressionFactory.cs).

### Проверка числа и проверка битов различаются

Mapperly для flags destination проверяет `value == (value & allowedMask)`, где
allowedMask — OR **всех** объявленных destination-констант, включая composites.
Source не обязан иметь FlagsAttribute. Проверяется уже приведённое значение:
[EnumCastMapping](https://github.com/riok/mapperly/blob/f87d48b12a6010a224ca26ad112fb48c07cd6d5d/src/Riok.Mapperly/Descriptors/Mappings/Enums/EnumCastMapping.cs),
[FlagsEnumToOtherEnumByValueCheckDefinedShouldCast](https://github.com/riok/mapperly/blob/f87d48b12a6010a224ca26ad112fb48c07cd6d5d/test/Riok.Mapperly.Tests/Mapping/EnumTest.cs).

Отсюда Pair = 3 разрешает 0, 1, 2, 3, а All = -1 — все биты своей ширины.
Это контракт «нет неизвестных битов», более широкий, чем «OR объявленных значений»;
проверка после cast также не защищает от сужения. [PR #510](https://github.com/riok/mapperly/pull/510)
добавил оптимизацию и поддержку flags, но просмотренное обсуждение не доказывает
пользовательский консенсус о предпочтительной строгости.

Enums.NET строит allFlags только из **одиночных** объявленных битов. Без custom
validator его Default принимает их комбинацию либо точное объявление:
[Enums.cs](https://github.com/TylerBrinkley/Enums.NET/blob/bdf10cebfa44727abe3dda63218e5410d8034263/Src/Enums.NET/Enums.cs),
[EnumCache.cs](https://github.com/TylerBrinkley/Enums.NET/blob/bdf10cebfa44727abe3dda63218e5410d8034263/Src/Enums.NET/EnumCache.cs).

[Rust bitflags](https://docs.rs/bitflags/latest/bitflags/index.html) считает известными
биты любых объявленных флагов, предупреждая о composites без самостоятельных битов.
Для внешнего протокола `_ = !0` может намеренно объявить известными все биты.
Объявленность, известные биты и допустимая комбинация — разные критерии;
[Enum.IsDefined](https://learn.microsoft.com/en-us/dotnet/api/system.enum.isdefined?view=net-10.0)
не заменяет выбора между ними.

### Строковый путь зависит от составных имён

Mapster подбирает объявленные значения от больших к меньшим, включая composites;
при неизвестном остатке возвращает число **всей** маски. Parser принимает числа.
[Flag_Enum_Is_Supported](https://github.com/MapsterMapper/Mapster/blob/cbc1e5f04e6e003744b04f83d4705670a85e459b/src/Mapster.Tests/WhenMappingEnums.cs):
6 → Six, 10 → Two, Eight, 7 → число.
[Helper](https://github.com/MapsterMapper/Mapster/blob/cbc1e5f04e6e003744b04f83d4705670a85e459b/src/Mapster.Core/Utils/Enum.cs).

AutoMapper использует стандартные [Enum.ToString](https://learn.microsoft.com/en-us/dotnet/api/system.enum.tostring?view=net-10.0)
и [Enum.TryParse](https://learn.microsoft.com/en-us/dotnet/api/system.enum.tryparse?view=net-10.0).
Его [flags-тест](https://github.com/LuckyPennySoftware/AutoMapper/blob/6e8697bc44f02fb54ef6a556a7d134e63485299e/src/UnitTests/Enumerations.cs)
переводит One|Four|Eight между одинаковыми именами и позициями; переименование
каждого бита пользовательским правилом этим не проверяется.

Следствие: добавление source-имени ReadWrite может заменить строку Read, Write
на ReadWrite. Если destination такого имени не имеет, результат изменится без
изменения отдельных флагов. ByBit Morphant устраняет эту зависимость: имя composite
не меняет разбиение. ByMask намеренно работает с целыми именами без строкового
промежуточного слоя и скрытого numeric fallback.

## Почему выбраны два режима

Одно переименование флага должно действовать во всех комбинациях — поэтому
**ByBit по умолчанию**. Пользователь, которому нужны точные whole-mask cases,
выбирает ByMask. Это самостоятельный вопрос: EnumMappingStrategy определяет
соответствие, MemberSelection — включение конвенции, coverage — диагностику.

В flags-to-flags режим един для Members, Auto, fallback и всех уровней IncludeBase. Он устраняет
неоднозначность «override маски или вклад бита» без смешанного двойного прохода
с повторными guards/locals. Числовая стратегия не меняет единицу обработки.
Using остаётся обычной фабрикой полной маски; отдельный callback Flags не нужен.

Для ByMask + ByName выбрано имя **целого** объявленного значения. Отвергнут вариант
дополнительно собирать неизвестные комбинации по именам битов: он потребовал бы
приоритета между whole names, composites и aliases. Цена выбранной простоты —
whole-mask overrides не сочетаются с автоматическим переводом остальных неназванных
комбинаций. Пустая маска имеет отдельный [контракт](ENUM_MAPPING_DESIGN.md#ноль-null-и-начальное-значение).

## Почему строгая целая маска — OR объявлений

Сравнение уже представимых чисел, без пользовательских overrides и range failures:

| Destination; проверяемое число | Все известные биты: Mapperly | Одиночные биты или точное объявление: Enums.NET Default | OR целых объявлений: Morphant |
|---|---|---|---|
| Read = 1, Write = 2; 3 | Да | Да | Да |
| Только Pair = 3; 1 | Да | Нет | Нет |
| Только Pair = 3; 3 | Да | Да | Да |
| Pair = 3, Audit = 4; 7 | Да | Нет | Да |
| Только All = -1; 1 | Да | Нет | Нет |
| Только All = -1; -1 | Да | Да | Да |

Ноль допустим как пустая комбинация во всех трёх моделях. Morphant разрешает
использовать Pair целиком и сочетать его с Audit без объявления каждого OR,
но не извлекать необъявленный одиночный бит. All = -1 не разрешает любое число.
Применение критерия к источнику и назначению, проверка отдельных битов
и алгоритм без перебора подмножеств описаны в [дизайне](ENUM_MAPPING_DESIGN.md#строгая-числовая-маска).

### Возможная настройка FlagsValidationMode

2026-12-30. Проработка настройки входит в [план 0.7.0](DESIGN_REVIEW_IMPLEMENTATION.md#настройки-сопоставления-и-проверки-enum).
В [F3](ENUM_MAPPING_ROADMAP.md#f3-как-проверять-числовую-маску) сравниваем
режимы для целой маски и отдельного бита. Названия и состав режимов пока рабочие.

```csharp
public enum FlagsValidationMode
{
    Default,
    DeclaredCombinations,
    KnownBits,
    DefinedOnly
}
```

`Default` продолжает наследование. Остальные значения задают критерий проверки.
Для примера возьмём `None = 0`, `ChannelMask = 3` и `Logging = 4`.

| Режим | Критерий | Допустимые значения в примере |
|---|---|---|
| `DeclaredCombinations` | OR целых объявленных значений, включая пустую комбинацию. Сохраняет правило F3 по умолчанию | 0, 3, 4, 7 |
| `KnownBits` | Каждый установленный бит встречается хотя бы в одном объявлении | 0–7 |
| `DefinedOnly` | Значение целиком совпадает с объявленной константой | 0, 3, 4 |

`KnownBits` пригодился бы, если во внешнем API `ChannelMask` обозначает два
независимых канала без отдельных констант. Тогда нужно принимать 1 и отклонять 8.
При числовом преобразовании в этот тип стандартный режим F3 отклонит 1,
а `EnumNumericValidation.AllowUndefined` пропустит даже 8.
Если каждый используемый бит объявлен отдельно, `KnownBits` и
`DeclaredCombinations` дают одинаковый результат.

`DefinedOnly` пригодился бы для протокола с закрытым списком разрешённых
значений. Например, комбинация `ChannelMask | Logging` допустима только
при наличии объявления со значением 7. Для этого режима остаётся открытым
вопрос, считать ли 0 допустимым без явного объявления.

Для единичных случаев достаточно `Members` или `Convert`. Общая настройка
позволила бы задать критерий сразу для нескольких пар маппера или проекта.

## Остальные решения: причины

| Решение | Зачем |
|---|---|
| Zero проходит правила один раз, затем конвенция даёт 0 | Пустая маска не требует объявления, но None можно переопределить; Explicit сохраняет свой смысл |
| FlagsMappingMode для flags-to-flags, string-to-flags и flags-to-string под ByName | Вклады объединяются OR либо строковым разделителем; числовой строковый вывод сохраняет всю маску |
| Порядок битов от младшего к старшему, в ширине source | Определённый порядок effects, независимый от aliases и объявлений; signed high bit последний |
| [Ошибка при доказанной недостижимости ветки](ENUM_MAPPING_DESIGN.md#недостижимые-правила-для-битов-и-токенов) | Разбиение исключает составную маску на одном бите и строку с разделителем на одном токене. Наследование со сменой единицы обработки запрещено по [F2](ENUM_MAPPING_ROADMAP.md#f2-что-получает-members-в-bybit-и-bymask). |

В [F4.1](ENUM_MAPPING_ROADMAP.md#f41-что-означает-null-из-правила-для-бита-или-токена)
отказались от досрочного выхода при `null` из правила. В строке
[`"Read;stop;boom"`](ENUM_MAPPING_SCENARIOS.md#82-null-из-правила-для-токена)
такой выход на `stop` скрыл бы ошибку на `boom`. Если обход завершился
без исключений, любой вклад `null` даёт [итоговый `null`](ENUM_MAPPING_DESIGN.md#ноль-null-и-начальное-значение).

Подробности не дублируются: [flags-контракт](ENUM_MAPPING_DESIGN.md#flags),
[coverage](ENUM_MAPPING_DESIGN.md#проверка-покрытия),
[проверки реализации](ENUM_MAPPING_DESIGN.md#generated-code-и-критерии-готовности).
Строковые направления описаны отдельно: [ввод](ENUM_MAPPING_DESIGN.md#строковый-ввод-flags),
[вывод](ENUM_MAPPING_DESIGN.md#строковый-вывод-flags).

## Строковые flags

Проверенные форматы, послужившие основой решения:

| Источник | Формат |
|---|---|
| [.NET Enum.TryParse](https://learn.microsoft.com/en-us/dotnet/api/system.enum.tryparse?view=net-10.0) | Имена через запятую, пробелы вокруг элементов; числовая строка целиком |
| [Mapster Enum.Parse](https://github.com/MapsterMapper/Mapster/blob/cbc1e5f04e6e003744b04f83d4705670a85e459b/src/Mapster.Core/Utils/Enum.cs) | Split по запятой, Trim элементов, OR; numeric parsing отдельного элемента тоже возможен; пустая строка даёт 0 |
| [Rust bitflags parser](https://docs.rs/bitflags/latest/bitflags/parser/index.html) | Имена и hex-токены через `\|`, с пробелами или без; case-sensitive |
| [Qt QMetaEnum](https://doc.qt.io/qt-6.8/qmetaenum.html#keysToValue) | Имена через `\|` |
| [.NET DataContractSerializer](https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/enumeration-types-in-data-contracts#flag-enumerations) | XML-список имён через пробел; неназванный ноль — пустой список |
| [FFmpeg disposition flags](https://ffmpeg.org/ffmpeg-all.html#Main-options) | `original+comment`; `+` добавляет флаг, `-` снимает, а не просто разделяет |
| [Enums.NET FormatFlags](https://github.com/TylerBrinkley/Enums.NET/blob/master/Src/Enums.NET/FlagEnums.cs) | Пользовательский строковый delimiter |

Дополнительно выполнены 25 проверок Enum.TryParse на .NET 10 с ignoreCase=true: `Read,Write`,
` Read , Write `, duplicates, composite name и `None,Read` принимаются;
`|`, `;`, пробел как разделитель, пустые элементы/строка и qualified names — нет.
Отдельные `0`, `3`, неназванное `8` принимаются; `0x3`, `1,2`, `Read,2` — нет.
Последние два результата не следует выводить из обобщённой формулировки remarks
в документации: здесь проверено реальное исполнение.

Настройка разделителей отложена. Morphant пока принимает `,`, `|`, `;` и сохраняет
имена с пробелами. В ByBit пустой токен сначала проходит Members, затем по конвенции
даёт 0; общий numeric parsing не наследуется от чужого parser. Нулевую маску конвенция
выводит объявленным именем либо как `"0"` без объявления; aliases требуют явного
выбора имени. Явный пустой строковый итог сохраняется.
Подробный контракт находится только в основном дизайне.
