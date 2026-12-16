export const importCopy = {
  en:{
    validRows:"Valid rows", fixRows:"Rows to correct", wrong_column_count:"Include exactly three columns: stockId, purchaseAmount and purchaseCurrency.",
    title:"Import vehicles", choose:"Choose CSV file", replace:"Replace CSV file", template:"Download CSV template",
    guide:"Use a UTF-8 CSV with up to 200 vehicles (128 KiB). Enter purchase prices in USD.",
    preview:"Preview", commit:"Confirm import", rows:"Preview rows", line:"Line", result:"Result", valid:"Valid",
    reading:"Checking file…", saving:"Saving vehicles…", ready:"Ready to import", corrected:"Correct the file and replace it.",
    saved:"Vehicles saved", readError:"Could not read this file. Select it again.",
    uncertain:"Could not confirm the save. Preview the file again to check which vehicles exist.",
    invalid_csv:"The file must contain valid UTF-8 and comma-separated CSV records.",
    invalid_headers:"Use the columns stockId, purchaseAmount, purchaseCurrency in that order.",
    file_too_large:"The file exceeds 128 KiB.", too_many_rows:"The file contains more than 200 vehicle rows.",
    empty_file:"Add at least one vehicle row.", unsupported_currency:"The purchase currency must be USD.",
    invalid_amount:"Enter a positive USD amount with up to two decimal places, for example 12000.00.",
    duplicate_in_file:"This stock ID is repeated in this file.", already_exists:"This stock ID already exists in inventory."
  },
  hy:{
    validRows:"Վավեր տողեր", fixRows:"Ուղղման ենթակա տողեր", wrong_column_count:"Տողում նշեք ճիշտ երեք սյուն՝ stockId, purchaseAmount և purchaseCurrency։",
    title:"Մեքենաների ներմուծում", choose:"Ընտրել CSV ֆայլ", replace:"Փոխարինել CSV ֆայլը", template:"Ներբեռնել CSV ձևանմուշը",
    guide:"Ընտրեք UTF-8 CSV ֆայլ՝ մինչև 200 մեքենայով և մինչև 128 ԿիԲ ծավալով։ Գնման գները նշեք ԱՄՆ դոլարով։",
    preview:"Նախադիտել", commit:"Հաստատել ներմուծումը", rows:"Նախադիտման տողեր", line:"Տող", result:"Արդյունք", valid:"Վավեր է",
    reading:"Ֆայլը ստուգվում է…", saving:"Մեքենաները պահպանվում են…", ready:"Պատրաստ է ներմուծման", corrected:"Ուղղեք ֆայլը և փոխարինեք այն։",
    saved:"Պահպանված մեքենաներ", readError:"Չհաջողվեց կարդալ ֆայլը։ Կրկին ընտրեք այն։",
    uncertain:"Պահպանումը չհաստատվեց։ Կրկին նախադիտեք ֆայլը՝ ստուգելու համար, թե որ մեքենաներն արդեն կան։",
    invalid_csv:"Ֆայլը պետք է լինի վավեր UTF-8 կոդավորմամբ և ստորակետերով բաժանված CSV ձևաչափով։",
    invalid_headers:"Սյուները նշեք այս հերթականությամբ՝ stockId, purchaseAmount, purchaseCurrency։",
    file_too_large:"Ֆայլի ծավալը գերազանցում է 128 ԿիԲ-ը։", too_many_rows:"Ֆայլում կա մեքենայի ավելի քան 200 տող։",
    empty_file:"Ավելացրեք մեքենայի առնվազն մեկ տող։", unsupported_currency:"Գնման արժույթը պետք է լինի USD։",
    invalid_amount:"Մուտքագրեք դրական գումար ԱՄՆ դոլարով՝ տասնորդական կետից հետո առավելագույնը երկու թվանշանով, օրինակ՝ 12000.00։",
    duplicate_in_file:"Մեքենայի այս կոդը կրկնվում է ֆայլում։", already_exists:"Այս կոդով մեքենան արդեն կա պաշարում։"
  },
  ru:{
    validRows:"Строк без ошибок", fixRows:"Строк для исправления", wrong_column_count:"Укажите ровно три столбца: stockId, purchaseAmount и purchaseCurrency.",
    title:"Импорт автомобилей", choose:"Выбрать CSV-файл", replace:"Заменить CSV-файл", template:"Скачать шаблон CSV",
    guide:"Выберите CSV в кодировке UTF-8 размером до 128 КиБ, до 200 автомобилей. Укажите закупочные цены в долларах США.",
    preview:"Предпросмотр", commit:"Подтвердить импорт", rows:"Строки предпросмотра", line:"Строка", result:"Результат", valid:"Без ошибок",
    reading:"Проверка файла…", saving:"Сохранение автомобилей…", ready:"Готово к импорту", corrected:"Исправьте файл и замените его.",
    saved:"Сохранено автомобилей", readError:"Не удалось прочитать файл. Выберите его ещё раз.",
    uncertain:"Сохранение не подтверждено. Ещё раз проверьте файл, чтобы увидеть, какие автомобили уже есть в учёте.",
    invalid_csv:"Используйте корректный CSV в кодировке UTF-8 с запятыми в качестве разделителей.",
    invalid_headers:"Укажите столбцы в порядке stockId, purchaseAmount, purchaseCurrency.",
    file_too_large:"Размер файла превышает 128 КиБ.", too_many_rows:"В файле больше 200 строк с автомобилями.",
    empty_file:"Добавьте хотя бы одну строку с автомобилем.", unsupported_currency:"Валютой покупки должен быть USD.",
    invalid_amount:"Введите положительную сумму в долларах США с точностью до двух знаков после точки, например 12000.00.",
    duplicate_in_file:"Этот код автомобиля повторяется в файле.", already_exists:"Автомобиль с таким кодом уже есть в учёте."
  }
};
