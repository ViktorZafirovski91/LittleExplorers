// ignore: unused_import
import 'package:intl/intl.dart' as intl;

import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for English (`en`).
class AppLocalizationsEn extends AppLocalizations {
  AppLocalizationsEn([String locale = 'en']) : super(locale);

  @override
  String get appTitle => 'WHY?';

  @override
  String get tagline => 'Ask why. Find out because.';

  @override
  String get email => 'Email';

  @override
  String get password => 'Password';

  @override
  String get signIn => 'Sign in';

  @override
  String get createAccount => 'Create account';

  @override
  String get signOut => 'Sign out';

  @override
  String get signInFailed =>
      'Sign-in failed. Check your email and password, and make sure your email is confirmed.';

  @override
  String get genericError => 'Something went wrong. Please try again.';

  @override
  String get networkError => 'Can\'t reach the server. Check your connection.';

  @override
  String get passwordHelp =>
      'At least 10 characters with upper and lower case letters and a digit.';

  @override
  String get acceptTerms => 'I agree to the terms and privacy policy';

  @override
  String get consentRequired => 'Please accept the terms to continue.';

  @override
  String get registerDone =>
      'Almost there! We sent you an email. Open the link in it to confirm your account, or enter the details from it below.';

  @override
  String get accountId => 'Account ID (from the email)';

  @override
  String get confirmCode => 'Confirmation code (from the email)';

  @override
  String get confirm => 'Confirm';

  @override
  String get confirmedMessage => 'Email confirmed. You can sign in now.';

  @override
  String get confirmFailed => 'That code didn\'t work.';

  @override
  String get profilesTitle => 'Who is playing?';

  @override
  String get addProfile => 'Add child profile';

  @override
  String get editProfile => 'Edit profile';

  @override
  String get deleteProfile => 'Delete profile';

  @override
  String get deleteProfileConfirm => 'Delete this profile?';

  @override
  String get delete => 'Delete';

  @override
  String get cancel => 'Cancel';

  @override
  String get save => 'Save';

  @override
  String get displayName => 'Nickname (not a real name)';

  @override
  String get displayNameHelp => 'Use a nickname. Never a full name.';

  @override
  String get avatar => 'Avatar';

  @override
  String get avatarFox => 'Fox';

  @override
  String get avatarOwl => 'Owl';

  @override
  String get avatarBear => 'Bear';

  @override
  String get avatarCat => 'Cat';

  @override
  String get avatarDog => 'Dog';

  @override
  String get avatarPanda => 'Panda';

  @override
  String get avatarLion => 'Lion';

  @override
  String get avatarFrog => 'Frog';

  @override
  String get ageBand => 'Age';

  @override
  String get appLanguage => 'App language';

  @override
  String get learningLanguage => 'Learning language';

  @override
  String get languageMk => 'Македонски';

  @override
  String get languageEn => 'English';

  @override
  String get fieldRequired => 'This field is required.';

  @override
  String get limitReached =>
      'Your plan has reached its limit of child profiles.';

  @override
  String get noProfiles => 'No child profiles yet. Add the first one.';

  @override
  String childHello(String name) {
    return 'Hello, $name!';
  }

  @override
  String get exitChildMode => 'Parent area';

  @override
  String get parentGate => 'Parent check';

  @override
  String get enterPin => 'Enter your parent PIN';

  @override
  String get pinWrong => 'Wrong PIN.';

  @override
  String get pinLocked => 'Too many tries. Please wait and try again later.';

  @override
  String get createPin => 'Create a 4-digit parent PIN';

  @override
  String get createPinHelp =>
      'The PIN keeps children out of settings and purchases.';

  @override
  String get pin => 'PIN';

  @override
  String get pinInvalid => 'The PIN must be 4 digits.';

  @override
  String get settings => 'Settings';

  @override
  String get changePin => 'Change PIN';

  @override
  String get currentPin => 'Current PIN';

  @override
  String get pinChanged => 'PIN saved.';

  @override
  String get deleteAccount => 'Delete account';

  @override
  String get deleteAccountWarning =>
      'Your account and all profiles will be deleted after 30 days.';

  @override
  String get deleteAccountConfirm => 'Enter your password to confirm.';

  @override
  String get accountDeletionRequested =>
      'Deletion requested. Your account is kept for 30 days. Sign in again and choose \"Cancel account deletion\" in Settings to keep it.';

  @override
  String get incorrectPassword => 'Incorrect password.';

  @override
  String get rateLimited =>
      'Too many attempts. Please wait a minute and try again.';

  @override
  String get emailInvalid => 'Enter a valid email address.';

  @override
  String get forgotPassword => 'Forgot password?';

  @override
  String get forgotPasswordHelp =>
      'Enter your email. If an account exists, we will send you a reset code.';

  @override
  String get sendResetCode => 'Send reset code';

  @override
  String get resetCode => 'Reset code (from the email)';

  @override
  String get newPassword => 'New password';

  @override
  String get resetPassword => 'Reset password';

  @override
  String get passwordResetDone => 'Password changed. You can sign in now.';

  @override
  String get resetFailed =>
      'That code didn\'t work or the password is too weak.';

  @override
  String get resetSent => 'If an account exists, we sent an email.';

  @override
  String get chooseLanguageTitle => 'Choose your language';

  @override
  String get continueLabel => 'Continue';

  @override
  String get notInYourLanguage => 'Not in your language yet';

  @override
  String get exportData => 'Export family data';

  @override
  String get exportDataHelp =>
      'Get a readable copy of your account, child profiles, consent records and learning data (progress, favourite questions and learning events).';

  @override
  String get exportDataPrepare => 'Prepare export';

  @override
  String get exportDataCopy => 'Copy to clipboard';

  @override
  String get exportDataCopied => 'Copied.';

  @override
  String get exportDataRetry => 'Try again';

  @override
  String get cancelDeletion => 'Cancel account deletion';

  @override
  String get cancelDeletionHelp =>
      'Changed your mind? Keep your account if you asked to delete it in the last 30 days.';

  @override
  String get cancelDeletionDone =>
      'Done. If a deletion was pending, it is cancelled and your account stays.';

  @override
  String cancelDeletionScheduled(DateTime date) {
    final intl.DateFormat dateDateFormat = intl.DateFormat.yMMMd(localeName);
    final String dateString = dateDateFormat.format(date);

    return 'Your account is scheduled to be deleted on $dateString. Tap to keep it.';
  }

  @override
  String get exploreTitle => 'What do you want to explore?';

  @override
  String questionCount(int count) {
    String _temp0 = intl.Intl.pluralLogic(
      count,
      locale: localeName,
      other: '$count questions',
      one: '1 question',
    );
    return '$_temp0';
  }

  @override
  String get noQuestionsInCategory => 'No questions here yet.';

  @override
  String get needsFirstLoad =>
      'Connect to the internet once so the questions can load.';

  @override
  String get loadFailed => 'The questions could not be loaded right now.';

  @override
  String get tryAgain => 'Try again';

  @override
  String get languageSwitchLabel => 'Language of this question';

  @override
  String get bilingualSetting => 'Show both languages';

  @override
  String get bilingualSettingHelp =>
      'Lets a child see a question in two languages at once. Turn off to keep one language per question.';

  @override
  String get bothLanguages => 'Both';

  @override
  String get layerSimple => 'The simple story';

  @override
  String get layerDeeper => 'A bit deeper';

  @override
  String get layerBig => 'The big picture';

  @override
  String get foldLayer => 'Hide';

  @override
  String get unfoldLayer => 'Show';

  @override
  String get wantMore => 'Want to know even more?';

  @override
  String layerSemantics(int n, int total, String label) {
    return 'Layer $n of $total: $label';
  }

  @override
  String get learningGoal => 'What you will learn';

  @override
  String get sourcesTitle => 'Where this comes from';

  @override
  String get relatedTitle => 'More to explore';

  @override
  String fallbackLabel(String language) {
    return 'Shown in $language.';
  }

  @override
  String lockedSemantics(String title) {
    return '$title, locked';
  }

  @override
  String get lockedDialogTitle => 'Premium question';

  @override
  String get lockedDialogBody =>
      'This question is part of Premium. Ask a grown-up to take a look in the parent area.';

  @override
  String get closeLabel => 'OK';

  @override
  String get dailyTitle => 'Question of the day';

  @override
  String get favoritesTitle => 'My favourites';

  @override
  String get progressTitle => 'My progress';

  @override
  String get addFavorite => 'Add to favourites';

  @override
  String get removeFavorite => 'Remove from favourites';

  @override
  String get favoriteLimit =>
      'You have a lot of favourites already. Remove one to add another.';

  @override
  String get saveFailed =>
      'That didn\'t work. Check your internet and try again.';

  @override
  String get noFavorites =>
      'No favourites yet. Tap the heart on a question to keep it here.';

  @override
  String get favoritesLoadFailed =>
      'Your favourites could not be loaded right now.';

  @override
  String get startQuiz => 'Try a quiz';

  @override
  String get quizTitle => 'Quiz';

  @override
  String quizProgress(int current, int total) {
    return 'Question $current of $total';
  }

  @override
  String get quizCorrect => 'That\'s right!';

  @override
  String quizWrong(String answer) {
    return 'Not quite. The right answer is: $answer';
  }

  @override
  String get quizNext => 'Next';

  @override
  String get quizFinish => 'See how I did';

  @override
  String quizResult(int correct, int total) {
    return 'You got $correct of $total right.';
  }

  @override
  String get quizResultNote => 'You can try as many times as you like.';

  @override
  String get quizTryAgain => 'Try again';

  @override
  String get quizBack => 'Back to the question';

  @override
  String get progressExplored => 'Questions explored';

  @override
  String get progressQuizzes => 'Quizzes finished';

  @override
  String get progressCategories => 'Categories explored';

  @override
  String get progressFavorites => 'Favourites';

  @override
  String get progressByCategory => 'By category';

  @override
  String categoryProgress(int done, int total) {
    return '$done of $total';
  }

  @override
  String get progressQuizSection => 'My quiz scores';

  @override
  String quizBestLast(int best, int latest, int total) {
    return 'Best: $best of $total · Last: $latest of $total';
  }

  @override
  String get progressEmpty =>
      'Nothing here yet. Open a question to start exploring!';

  @override
  String get progressLoadFailed =>
      'Your progress could not be loaded right now.';

  @override
  String get searchHint => 'Search questions';

  @override
  String get searchClear => 'Clear';

  @override
  String get searchPrompt =>
      'Type a word to find questions. Latin or Cyrillic letters both work.';

  @override
  String get searchNoResults => 'No questions found. Try another word.';

  @override
  String get reportProblem => 'Report a problem';

  @override
  String get reportTitle => 'What is wrong?';

  @override
  String get reportReasonWrongFact => 'Something is not true';

  @override
  String get reportReasonUnclear => 'I do not understand it';

  @override
  String get reportReasonTypo => 'A word is wrong or has a typo';

  @override
  String get reportReasonQuiz => 'The quiz answer is wrong';

  @override
  String get reportReasonInappropriate => 'It is not right for kids';

  @override
  String get reportReasonOther => 'Something else';

  @override
  String get reportSent => 'Thank you! We will have a look.';

  @override
  String get reportRateLimited =>
      'You have sent a lot of reports. Please try again later.';

  @override
  String get reportFailed =>
      'That didn\'t work. Check your internet and try again.';

  @override
  String get reportPickerButton => 'Report a problem with a question';

  @override
  String get reportPickerTitle => 'Report a problem';

  @override
  String get reportPickerSearchHint => 'Search opened questions';

  @override
  String get reportPickerEmpty =>
      'Nothing to report yet: this child has not opened a question.';

  @override
  String get reportPickerNoMatch => 'No opened question matches.';

  @override
  String get reportPickerUnavailable =>
      'The questions could not be loaded. Check your internet and try again.';

  @override
  String get reportPickerReported => 'Reported';

  @override
  String reportPickerLastOpened(String date) {
    return 'Last opened: $date';
  }

  @override
  String get dashboardTitle => 'Family dashboard';

  @override
  String get dashboardPeriodWeek => '7 days';

  @override
  String get dashboardPeriodMonth => '30 days';

  @override
  String get dashboardPeriodAll => 'All time';

  @override
  String dashboardLastActivity(String date) {
    return 'Last activity: $date';
  }

  @override
  String get dashboardNoActivityYet => 'No activity yet.';

  @override
  String get dashboardEmpty => 'Nothing explored in this period.';

  @override
  String get dashboardRecentFavorites => 'Recent favourites';

  @override
  String get dashboardNoFavorites => 'No favourites yet.';

  @override
  String get dashboardRecentQuizzes => 'Recent quizzes';

  @override
  String get dashboardNoQuizzes => 'No quizzes in this period.';

  @override
  String dashboardQuizScore(int correct, int total) {
    return '$correct of $total';
  }

  @override
  String get dashboardLoadFailed =>
      'This child\'s activity could not be loaded.';

  @override
  String get dashboardAccountSection => 'Account and data';

  @override
  String get dashboardAccountSettings => 'Account settings and deletion';

  @override
  String get confirmingEmail => 'Confirming your email…';

  @override
  String get goToSignIn => 'Go to sign in';

  @override
  String get linkIncomplete =>
      'This link is incomplete. Open the link from the email again, or request a new one.';

  @override
  String resetLinkIntro(String email) {
    return 'Choose a new password for $email.';
  }

  @override
  String get exportDataDownload => 'Download file';

  @override
  String get exportDataDownloaded => 'Download started.';

  @override
  String get portalChildNote =>
      'Learning for children happens in the mobile app. Here you manage the account and the child profiles.';

  @override
  String get portalManageProfiles => 'Child profiles';

  @override
  String get dashboardPeriodGroup => 'Show activity for';

  @override
  String get dashboardLoading => 'Loading activity';
}
