// ignore: unused_import
import 'package:intl/intl.dart' as intl;

import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for Macedonian (`mk`).
class AppLocalizationsMk extends AppLocalizations {
  AppLocalizationsMk([String locale = 'mk']) : super(locale);

  @override
  String get appTitle => 'ЗОШТО?';

  @override
  String get tagline => 'Прашувај зошто. Дознај затоа што.';

  @override
  String get email => 'Е-пошта';

  @override
  String get password => 'Лозинка';

  @override
  String get signIn => 'Најави се';

  @override
  String get createAccount => 'Создај сметка';

  @override
  String get signOut => 'Одјави се';

  @override
  String get signInFailed =>
      'Најавата не успеа. Провери ја е-поштата и лозинката и потврди ја е-поштата.';

  @override
  String get genericError => 'Нешто тргна наопаку. Обиди се повторно.';

  @override
  String get networkError =>
      'Не може да се поврзе со серверот. Провери ја врската.';

  @override
  String get passwordHelp => 'Најмалку 10 знаци со големи и мали букви и број.';

  @override
  String get acceptTerms =>
      'Се согласувам со условите и политиката за приватност';

  @override
  String get consentRequired => 'Прифати ги условите за да продолжиш.';

  @override
  String get registerDone =>
      'Скоро готово! Испративме е-порака. Отвори ја врската во неа за да го потврдиш профилот или внеси ги податоците од неа подолу.';

  @override
  String get accountId => 'ID на профилот (од е-пораката)';

  @override
  String get confirmCode => 'Код за потврда (од е-пораката)';

  @override
  String get confirm => 'Потврди';

  @override
  String get confirmedMessage =>
      'Е-поштата е потврдена. Сега можеш да се најавиш.';

  @override
  String get confirmFailed => 'Кодот не е точен.';

  @override
  String get profilesTitle => 'Кој игра?';

  @override
  String get addProfile => 'Додај детски профил';

  @override
  String get editProfile => 'Уреди профил';

  @override
  String get deleteProfile => 'Избриши профил';

  @override
  String get deleteProfileConfirm => 'Да се избрише овој профил?';

  @override
  String get delete => 'Избриши';

  @override
  String get cancel => 'Откажи';

  @override
  String get save => 'Зачувај';

  @override
  String get displayName => 'Прекар (не вистинско име)';

  @override
  String get displayNameHelp => 'Користи прекар. Никогаш целосно име.';

  @override
  String get avatar => 'Аватар';

  @override
  String get avatarFox => 'Лисица';

  @override
  String get avatarOwl => 'Бувка';

  @override
  String get avatarBear => 'Мечка';

  @override
  String get avatarCat => 'Мачка';

  @override
  String get avatarDog => 'Куче';

  @override
  String get avatarPanda => 'Панда';

  @override
  String get avatarLion => 'Лав';

  @override
  String get avatarFrog => 'Жаба';

  @override
  String get ageBand => 'Возраст';

  @override
  String get appLanguage => 'Јазик на апликацијата';

  @override
  String get learningLanguage => 'Јазик за учење';

  @override
  String get languageMk => 'Македонски';

  @override
  String get languageEn => 'English';

  @override
  String get fieldRequired => 'Ова поле е задолжително.';

  @override
  String get limitReached => 'Пакетот го достигна лимитот на детски профили.';

  @override
  String get noProfiles => 'Сè уште нема детски профили. Додај го првиот.';

  @override
  String childHello(String name) {
    return 'Здраво, $name!';
  }

  @override
  String get exitChildMode => 'Родителски дел';

  @override
  String get parentGate => 'Родителска проверка';

  @override
  String get enterPin => 'Внеси го родителскиот PIN';

  @override
  String get pinWrong => 'Погрешен PIN.';

  @override
  String get pinLocked => 'Премногу обиди. Почекај и обиди се подоцна.';

  @override
  String get createPin => 'Создај 4-цифрен родителски PIN';

  @override
  String get createPinHelp =>
      'PIN-от ги чува поставките и купувањата подалеку од децата.';

  @override
  String get pin => 'PIN';

  @override
  String get pinInvalid => 'PIN-от мора да има 4 цифри.';

  @override
  String get settings => 'Поставки';

  @override
  String get changePin => 'Промени PIN';

  @override
  String get currentPin => 'Тековен PIN';

  @override
  String get pinChanged => 'PIN-от е зачуван.';

  @override
  String get deleteAccount => 'Избриши профил';

  @override
  String get deleteAccountWarning =>
      'Профилот и сите детски профили ќе се избришат по 30 дена.';

  @override
  String get deleteAccountConfirm => 'Внеси ја лозинката за потврда.';

  @override
  String get accountDeletionRequested =>
      'Бришењето е побарано. Профилот се чува 30 дена. Најави се повторно и избери „Откажи го бришењето на профилот“ во Поставки за да го задржиш.';

  @override
  String get incorrectPassword => 'Погрешна лозинка.';

  @override
  String get rateLimited =>
      'Премногу обиди. Почекај малку и обиди се повторно.';

  @override
  String get emailInvalid => 'Внеси валидна е-пошта.';

  @override
  String get forgotPassword => 'Ја заборави лозинката?';

  @override
  String get forgotPasswordHelp =>
      'Внеси ја е-поштата. Ако профилот постои, ќе испратиме код за ресетирање.';

  @override
  String get sendResetCode => 'Испрати код';

  @override
  String get resetCode => 'Код за ресетирање (од е-пораката)';

  @override
  String get newPassword => 'Нова лозинка';

  @override
  String get resetPassword => 'Ресетирај лозинка';

  @override
  String get passwordResetDone =>
      'Лозинката е променета. Сега можеш да се најавиш.';

  @override
  String get resetFailed => 'Кодот не е точен или лозинката е преслаба.';

  @override
  String get resetSent => 'Ако профилот постои, испративме е-порака.';

  @override
  String get chooseLanguageTitle => 'Избери јазик';

  @override
  String get continueLabel => 'Продолжи';

  @override
  String get notInYourLanguage => 'Уште не е на твојот јазик';

  @override
  String get exportData => 'Извези ги податоците на семејството';

  @override
  String get exportDataHelp =>
      'Добиј читлива копија од профилот, детските профили, согласностите и податоците за учење (напредок, омилени прашања и настани при учење).';

  @override
  String get exportDataPrepare => 'Подготви извоз';

  @override
  String get exportDataCopy => 'Копирај';

  @override
  String get exportDataCopied => 'Копирано.';

  @override
  String get exportDataRetry => 'Обиди се повторно';

  @override
  String get cancelDeletion => 'Откажи го бришењето на профилот';

  @override
  String get cancelDeletionHelp =>
      'Се премисли? Задржи го профилот ако си побарал бришење во последните 30 дена.';

  @override
  String get cancelDeletionDone =>
      'Готово. Ако имаше побарано бришење, тоа е откажано и профилот останува.';

  @override
  String cancelDeletionScheduled(DateTime date) {
    final intl.DateFormat dateDateFormat = intl.DateFormat.yMMMd(localeName);
    final String dateString = dateDateFormat.format(date);

    return 'Профилот е закажан за бришење на $dateString. Допри за да го задржиш.';
  }

  @override
  String get exploreTitle => 'Што сакаш да истражуваш?';

  @override
  String questionCount(int count) {
    String _temp0 = intl.Intl.pluralLogic(
      count,
      locale: localeName,
      other: '$count прашања',
      one: '1 прашање',
    );
    return '$_temp0';
  }

  @override
  String get noQuestionsInCategory => 'Овде сè уште нема прашања.';

  @override
  String get needsFirstLoad =>
      'Поврзи се на интернет еднаш за да се вчитаат прашањата.';

  @override
  String get loadFailed => 'Прашањата не можеа да се вчитаат во моментов.';

  @override
  String get tryAgain => 'Обиди се повторно';

  @override
  String get languageSwitchLabel => 'Јазик на ова прашање';

  @override
  String get bilingualSetting => 'Прикажи ги двата јазика';

  @override
  String get bilingualSettingHelp =>
      'Дозволува детето да го види прашањето на два јазика одеднаш. Исклучи за еден јазик по прашање.';

  @override
  String get bothLanguages => 'Двата';

  @override
  String get layerSimple => 'Едноставната приказна';

  @override
  String get layerDeeper => 'Малку подлабоко';

  @override
  String get layerBig => 'Целата слика';

  @override
  String get foldLayer => 'Скриј';

  @override
  String get unfoldLayer => 'Прикажи';

  @override
  String get wantMore => 'Сакаш да знаеш уште повеќе?';

  @override
  String layerSemantics(int n, int total, String label) {
    return 'Слој $n од $total: $label';
  }

  @override
  String get learningGoal => 'Што ќе научиш';

  @override
  String get sourcesTitle => 'Од каде е ова';

  @override
  String get relatedTitle => 'Истражи уште';

  @override
  String fallbackLabel(String language) {
    return 'Прикажано на $language.';
  }

  @override
  String lockedSemantics(String title) {
    return '$title, заклучено';
  }

  @override
  String get lockedDialogTitle => 'Премиум прашање';

  @override
  String get lockedDialogBody =>
      'Ова прашање е дел од Премиум. Побарај од возрасен да погледне во родителскиот дел.';

  @override
  String get closeLabel => 'Во ред';

  @override
  String get dailyTitle => 'Прашање на денот';

  @override
  String get favoritesTitle => 'Мои омилени';

  @override
  String get progressTitle => 'Мојот напредок';

  @override
  String get addFavorite => 'Додај во омилени';

  @override
  String get removeFavorite => 'Отстрани од омилени';

  @override
  String get favoriteLimit =>
      'Веќе имаш многу омилени. Отстрани едно за да додадеш ново.';

  @override
  String get saveFailed =>
      'Не успеа. Провери го интернетот и обиди се повторно.';

  @override
  String get noFavorites =>
      'Сè уште нема омилени. Допри го срцето на некое прашање за да го чуваш овде.';

  @override
  String get favoritesLoadFailed =>
      'Омилените не можеа да се вчитаат во моментов.';

  @override
  String get startQuiz => 'Пробај квиз';

  @override
  String get quizTitle => 'Квиз';

  @override
  String quizProgress(int current, int total) {
    return 'Прашање $current од $total';
  }

  @override
  String get quizCorrect => 'Точно!';

  @override
  String quizWrong(String answer) {
    return 'Не баш. Точниот одговор е: $answer';
  }

  @override
  String get quizNext => 'Следно';

  @override
  String get quizFinish => 'Види како ти појде';

  @override
  String quizResult(int correct, int total) {
    return 'Точни ти се $correct од $total.';
  }

  @override
  String get quizResultNote => 'Можеш да пробаш колку пати сакаш.';

  @override
  String get quizTryAgain => 'Обиди се повторно';

  @override
  String get quizBack => 'Назад кон прашањето';

  @override
  String get progressExplored => 'Истражени прашања';

  @override
  String get progressQuizzes => 'Завршени квизови';

  @override
  String get progressCategories => 'Истражени категории';

  @override
  String get progressFavorites => 'Омилени';

  @override
  String get progressByCategory => 'По категории';

  @override
  String categoryProgress(int done, int total) {
    return '$done од $total';
  }

  @override
  String get progressQuizSection => 'Мои резултати од квизови';

  @override
  String quizBestLast(int best, int latest, int total) {
    return 'Најдобро: $best од $total · Последно: $latest од $total';
  }

  @override
  String get progressEmpty =>
      'Овде сè уште нема ништо. Отвори прашање и почни да истражуваш!';

  @override
  String get progressLoadFailed =>
      'Напредокот не можеше да се вчита во моментов.';

  @override
  String get searchHint => 'Барај прашања';

  @override
  String get searchClear => 'Исчисти';

  @override
  String get searchPrompt =>
      'Напиши збор за да најдеш прашања. Работат и латиница и кирилица.';

  @override
  String get searchNoResults => 'Нема пронајдени прашања. Пробај друг збор.';

  @override
  String get reportProblem => 'Пријави проблем';

  @override
  String get reportTitle => 'Што не е во ред?';

  @override
  String get reportReasonWrongFact => 'Нешто не е точно';

  @override
  String get reportReasonUnclear => 'Не го разбирам';

  @override
  String get reportReasonTypo => 'Погрешен збор или печатна грешка';

  @override
  String get reportReasonQuiz => 'Одговорот во квизот е погрешен';

  @override
  String get reportReasonInappropriate => 'Не е соодветно за деца';

  @override
  String get reportReasonOther => 'Нешто друго';

  @override
  String get reportSent => 'Благодарам! Ќе погледнеме.';

  @override
  String get reportRateLimited =>
      'Испрати многу пријави. Обиди се повторно подоцна.';

  @override
  String get reportFailed =>
      'Не успеа. Провери го интернетот и обиди се повторно.';

  @override
  String get reportPickerButton => 'Пријави проблем со прашање';

  @override
  String get reportPickerTitle => 'Пријави проблем';

  @override
  String get reportPickerSearchHint => 'Пребарај отворени прашања';

  @override
  String get reportPickerEmpty =>
      'Сè уште нема што да се пријави: ова дете нема отворено ниту едно прашање.';

  @override
  String get reportPickerNoMatch => 'Ниедно отворено прашање не одговара.';

  @override
  String get reportPickerUnavailable =>
      'Прашањата не можат да се вчитаат. Провери го интернетот и обиди се повторно.';

  @override
  String get reportPickerReported => 'Пријавено';

  @override
  String reportPickerLastOpened(String date) {
    return 'Последно отворено: $date';
  }

  @override
  String get dashboardTitle => 'Семејна табла';

  @override
  String get dashboardPeriodWeek => '7 дена';

  @override
  String get dashboardPeriodMonth => '30 дена';

  @override
  String get dashboardPeriodAll => 'Досега';

  @override
  String dashboardLastActivity(String date) {
    return 'Последна активност: $date';
  }

  @override
  String get dashboardNoActivityYet => 'Сè уште нема активност.';

  @override
  String get dashboardEmpty => 'Во овој период нема истражување.';

  @override
  String get dashboardRecentFavorites => 'Скорашни омилени';

  @override
  String get dashboardNoFavorites => 'Сè уште нема омилени.';

  @override
  String get dashboardRecentQuizzes => 'Скорашни квизови';

  @override
  String get dashboardNoQuizzes => 'Нема квизови во овој период.';

  @override
  String dashboardQuizScore(int correct, int total) {
    return '$correct од $total';
  }

  @override
  String get dashboardLoadFailed =>
      'Активноста на ова дете не може да се вчита.';

  @override
  String get dashboardAccountSection => 'Сметка и податоци';

  @override
  String get dashboardAccountSettings => 'Поставки на сметката и бришење';

  @override
  String get confirmingEmail => 'Ја потврдуваме твојата е-пошта…';

  @override
  String get goToSignIn => 'Оди на најава';

  @override
  String get linkIncomplete =>
      'Оваа врска е нецелосна. Отвори ја врската од е-поштата повторно или побарај нова.';

  @override
  String resetLinkIntro(String email) {
    return 'Избери нова лозинка за $email.';
  }

  @override
  String get exportDataDownload => 'Преземи датотека';

  @override
  String get exportDataDownloaded => 'Преземањето започна.';

  @override
  String get portalChildNote =>
      'Учењето за децата е во мобилната апликација. Тука ја управуваш сметката и детските профили.';

  @override
  String get portalManageProfiles => 'Детски профили';

  @override
  String get dashboardPeriodGroup => 'Прикажи активност за';

  @override
  String get dashboardLoading => 'Се вчитува активноста';
}
