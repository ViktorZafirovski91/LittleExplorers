import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:material_ui/material_ui.dart' show GlobalMaterialLocalizations;
import 'package:intl/intl.dart' as intl;

import 'app_localizations_en.dart';
import 'app_localizations_mk.dart';

// ignore_for_file: type=lint

/// Callers can lookup localized strings with an instance of AppLocalizations
/// returned by `AppLocalizations.of(context)`.
///
/// Applications need to include `AppLocalizations.delegate()` in their app's
/// `localizationDelegates` list, and the locales they support in the app's
/// `supportedLocales` list. For example:
///
/// ```dart
/// import 'l10n/app_localizations.dart';
///
/// return MaterialApp(
///   localizationsDelegates: AppLocalizations.localizationsDelegates,
///   supportedLocales: AppLocalizations.supportedLocales,
///   home: MyApplicationHome(),
/// );
/// ```
///
/// ## Update pubspec.yaml
///
/// Please make sure to update your pubspec.yaml to include the following
/// packages:
///
/// ```yaml
/// dependencies:
///   # Internationalization support.
///   flutter_localizations:
///     sdk: flutter
///   intl: any # Use the pinned version from flutter_localizations
///
///   # Rest of dependencies
/// ```
///
/// ## iOS Applications
///
/// iOS applications define key application metadata, including supported
/// locales, in an Info.plist file that is built into the application bundle.
/// To configure the locales supported by your app, you’ll need to edit this
/// file.
///
/// First, open your project’s ios/Runner.xcworkspace Xcode workspace file.
/// Then, in the Project Navigator, open the Info.plist file under the Runner
/// project’s Runner folder.
///
/// Next, select the Information Property List item, select Add Item from the
/// Editor menu, then select Localizations from the pop-up menu.
///
/// Select and expand the newly-created Localizations item then, for each
/// locale your application supports, add a new item and select the locale
/// you wish to add from the pop-up menu in the Value field. This list should
/// be consistent with the languages listed in the AppLocalizations.supportedLocales
/// property.
abstract class AppLocalizations {
  AppLocalizations(String locale)
    : localeName = intl.Intl.canonicalizedLocale(locale.toString());

  final String localeName;

  static AppLocalizations? of(BuildContext context) {
    return Localizations.of<AppLocalizations>(context, AppLocalizations);
  }

  static const LocalizationsDelegate<AppLocalizations> delegate =
      _AppLocalizationsDelegate();

  /// A list of this localizations delegate along with the default localizations
  /// delegates.
  ///
  /// Returns a list of localizations delegates containing this delegate along with
  /// GlobalMaterialLocalizations.delegates.
  ///
  /// Additional delegates can be added by appending to this list in
  /// MaterialApp. This list does not have to be used at all if a custom list
  /// of delegates is preferred or required.
  static const List<LocalizationsDelegate<dynamic>> localizationsDelegates =
      <LocalizationsDelegate<dynamic>>[
        delegate,
        ...GlobalMaterialLocalizations.delegates,
      ];

  /// A list of this localizations delegate's supported locales.
  static const List<Locale> supportedLocales = <Locale>[
    Locale('en'),
    Locale('mk'),
  ];

  /// No description provided for @appTitle.
  ///
  /// In en, this message translates to:
  /// **'WHY?'**
  String get appTitle;

  /// No description provided for @tagline.
  ///
  /// In en, this message translates to:
  /// **'Ask why. Find out because.'**
  String get tagline;

  /// No description provided for @email.
  ///
  /// In en, this message translates to:
  /// **'Email'**
  String get email;

  /// No description provided for @password.
  ///
  /// In en, this message translates to:
  /// **'Password'**
  String get password;

  /// No description provided for @signIn.
  ///
  /// In en, this message translates to:
  /// **'Sign in'**
  String get signIn;

  /// No description provided for @createAccount.
  ///
  /// In en, this message translates to:
  /// **'Create account'**
  String get createAccount;

  /// No description provided for @signOut.
  ///
  /// In en, this message translates to:
  /// **'Sign out'**
  String get signOut;

  /// No description provided for @signInFailed.
  ///
  /// In en, this message translates to:
  /// **'Sign-in failed. Check your email and password, and make sure your email is confirmed.'**
  String get signInFailed;

  /// No description provided for @genericError.
  ///
  /// In en, this message translates to:
  /// **'Something went wrong. Please try again.'**
  String get genericError;

  /// No description provided for @networkError.
  ///
  /// In en, this message translates to:
  /// **'Can\'t reach the server. Check your connection.'**
  String get networkError;

  /// No description provided for @passwordHelp.
  ///
  /// In en, this message translates to:
  /// **'At least 10 characters with upper and lower case letters and a digit.'**
  String get passwordHelp;

  /// No description provided for @acceptTerms.
  ///
  /// In en, this message translates to:
  /// **'I agree to the terms and privacy policy'**
  String get acceptTerms;

  /// No description provided for @consentRequired.
  ///
  /// In en, this message translates to:
  /// **'Please accept the terms to continue.'**
  String get consentRequired;

  /// No description provided for @registerDone.
  ///
  /// In en, this message translates to:
  /// **'Almost there! We sent you an email. Open the link in it to confirm your account, or enter the details from it below.'**
  String get registerDone;

  /// No description provided for @accountId.
  ///
  /// In en, this message translates to:
  /// **'Account ID (from the email)'**
  String get accountId;

  /// No description provided for @confirmCode.
  ///
  /// In en, this message translates to:
  /// **'Confirmation code (from the email)'**
  String get confirmCode;

  /// No description provided for @confirm.
  ///
  /// In en, this message translates to:
  /// **'Confirm'**
  String get confirm;

  /// No description provided for @confirmedMessage.
  ///
  /// In en, this message translates to:
  /// **'Email confirmed. You can sign in now.'**
  String get confirmedMessage;

  /// No description provided for @confirmFailed.
  ///
  /// In en, this message translates to:
  /// **'That code didn\'t work.'**
  String get confirmFailed;

  /// No description provided for @profilesTitle.
  ///
  /// In en, this message translates to:
  /// **'Who is playing?'**
  String get profilesTitle;

  /// No description provided for @addProfile.
  ///
  /// In en, this message translates to:
  /// **'Add child profile'**
  String get addProfile;

  /// No description provided for @editProfile.
  ///
  /// In en, this message translates to:
  /// **'Edit profile'**
  String get editProfile;

  /// No description provided for @deleteProfile.
  ///
  /// In en, this message translates to:
  /// **'Delete profile'**
  String get deleteProfile;

  /// No description provided for @deleteProfileConfirm.
  ///
  /// In en, this message translates to:
  /// **'Delete this profile?'**
  String get deleteProfileConfirm;

  /// No description provided for @delete.
  ///
  /// In en, this message translates to:
  /// **'Delete'**
  String get delete;

  /// No description provided for @cancel.
  ///
  /// In en, this message translates to:
  /// **'Cancel'**
  String get cancel;

  /// No description provided for @save.
  ///
  /// In en, this message translates to:
  /// **'Save'**
  String get save;

  /// No description provided for @displayName.
  ///
  /// In en, this message translates to:
  /// **'Nickname (not a real name)'**
  String get displayName;

  /// No description provided for @displayNameHelp.
  ///
  /// In en, this message translates to:
  /// **'Use a nickname. Never a full name.'**
  String get displayNameHelp;

  /// No description provided for @avatar.
  ///
  /// In en, this message translates to:
  /// **'Avatar'**
  String get avatar;

  /// No description provided for @avatarFox.
  ///
  /// In en, this message translates to:
  /// **'Fox'**
  String get avatarFox;

  /// No description provided for @avatarOwl.
  ///
  /// In en, this message translates to:
  /// **'Owl'**
  String get avatarOwl;

  /// No description provided for @avatarBear.
  ///
  /// In en, this message translates to:
  /// **'Bear'**
  String get avatarBear;

  /// No description provided for @avatarCat.
  ///
  /// In en, this message translates to:
  /// **'Cat'**
  String get avatarCat;

  /// No description provided for @avatarDog.
  ///
  /// In en, this message translates to:
  /// **'Dog'**
  String get avatarDog;

  /// No description provided for @avatarPanda.
  ///
  /// In en, this message translates to:
  /// **'Panda'**
  String get avatarPanda;

  /// No description provided for @avatarLion.
  ///
  /// In en, this message translates to:
  /// **'Lion'**
  String get avatarLion;

  /// No description provided for @avatarFrog.
  ///
  /// In en, this message translates to:
  /// **'Frog'**
  String get avatarFrog;

  /// No description provided for @ageBand.
  ///
  /// In en, this message translates to:
  /// **'Age'**
  String get ageBand;

  /// No description provided for @appLanguage.
  ///
  /// In en, this message translates to:
  /// **'App language'**
  String get appLanguage;

  /// No description provided for @learningLanguage.
  ///
  /// In en, this message translates to:
  /// **'Learning language'**
  String get learningLanguage;

  /// No description provided for @languageMk.
  ///
  /// In en, this message translates to:
  /// **'Македонски'**
  String get languageMk;

  /// No description provided for @languageEn.
  ///
  /// In en, this message translates to:
  /// **'English'**
  String get languageEn;

  /// No description provided for @fieldRequired.
  ///
  /// In en, this message translates to:
  /// **'This field is required.'**
  String get fieldRequired;

  /// No description provided for @limitReached.
  ///
  /// In en, this message translates to:
  /// **'Your plan has reached its limit of child profiles.'**
  String get limitReached;

  /// No description provided for @noProfiles.
  ///
  /// In en, this message translates to:
  /// **'No child profiles yet. Add the first one.'**
  String get noProfiles;

  /// No description provided for @childHello.
  ///
  /// In en, this message translates to:
  /// **'Hello, {name}!'**
  String childHello(String name);

  /// No description provided for @exitChildMode.
  ///
  /// In en, this message translates to:
  /// **'Parent area'**
  String get exitChildMode;

  /// No description provided for @parentGate.
  ///
  /// In en, this message translates to:
  /// **'Parent check'**
  String get parentGate;

  /// No description provided for @enterPin.
  ///
  /// In en, this message translates to:
  /// **'Enter your parent PIN'**
  String get enterPin;

  /// No description provided for @pinWrong.
  ///
  /// In en, this message translates to:
  /// **'Wrong PIN.'**
  String get pinWrong;

  /// No description provided for @pinLocked.
  ///
  /// In en, this message translates to:
  /// **'Too many tries. Please wait and try again later.'**
  String get pinLocked;

  /// No description provided for @createPin.
  ///
  /// In en, this message translates to:
  /// **'Create a 4-digit parent PIN'**
  String get createPin;

  /// No description provided for @createPinHelp.
  ///
  /// In en, this message translates to:
  /// **'The PIN keeps children out of settings and purchases.'**
  String get createPinHelp;

  /// No description provided for @pin.
  ///
  /// In en, this message translates to:
  /// **'PIN'**
  String get pin;

  /// No description provided for @pinInvalid.
  ///
  /// In en, this message translates to:
  /// **'The PIN must be 4 digits.'**
  String get pinInvalid;

  /// No description provided for @settings.
  ///
  /// In en, this message translates to:
  /// **'Settings'**
  String get settings;

  /// No description provided for @changePin.
  ///
  /// In en, this message translates to:
  /// **'Change PIN'**
  String get changePin;

  /// No description provided for @currentPin.
  ///
  /// In en, this message translates to:
  /// **'Current PIN'**
  String get currentPin;

  /// No description provided for @pinChanged.
  ///
  /// In en, this message translates to:
  /// **'PIN saved.'**
  String get pinChanged;

  /// No description provided for @deleteAccount.
  ///
  /// In en, this message translates to:
  /// **'Delete account'**
  String get deleteAccount;

  /// No description provided for @deleteAccountWarning.
  ///
  /// In en, this message translates to:
  /// **'Your account and all profiles will be deleted after 30 days.'**
  String get deleteAccountWarning;

  /// No description provided for @deleteAccountConfirm.
  ///
  /// In en, this message translates to:
  /// **'Enter your password to confirm.'**
  String get deleteAccountConfirm;

  /// No description provided for @accountDeletionRequested.
  ///
  /// In en, this message translates to:
  /// **'Deletion requested. Your account is kept for 30 days. Sign in again and choose \"Cancel account deletion\" in Settings to keep it.'**
  String get accountDeletionRequested;

  /// No description provided for @incorrectPassword.
  ///
  /// In en, this message translates to:
  /// **'Incorrect password.'**
  String get incorrectPassword;

  /// No description provided for @rateLimited.
  ///
  /// In en, this message translates to:
  /// **'Too many attempts. Please wait a minute and try again.'**
  String get rateLimited;

  /// No description provided for @emailInvalid.
  ///
  /// In en, this message translates to:
  /// **'Enter a valid email address.'**
  String get emailInvalid;

  /// No description provided for @forgotPassword.
  ///
  /// In en, this message translates to:
  /// **'Forgot password?'**
  String get forgotPassword;

  /// No description provided for @forgotPasswordHelp.
  ///
  /// In en, this message translates to:
  /// **'Enter your email. If an account exists, we will send you a reset code.'**
  String get forgotPasswordHelp;

  /// No description provided for @sendResetCode.
  ///
  /// In en, this message translates to:
  /// **'Send reset code'**
  String get sendResetCode;

  /// No description provided for @resetCode.
  ///
  /// In en, this message translates to:
  /// **'Reset code (from the email)'**
  String get resetCode;

  /// No description provided for @newPassword.
  ///
  /// In en, this message translates to:
  /// **'New password'**
  String get newPassword;

  /// No description provided for @resetPassword.
  ///
  /// In en, this message translates to:
  /// **'Reset password'**
  String get resetPassword;

  /// No description provided for @passwordResetDone.
  ///
  /// In en, this message translates to:
  /// **'Password changed. You can sign in now.'**
  String get passwordResetDone;

  /// No description provided for @resetFailed.
  ///
  /// In en, this message translates to:
  /// **'That code didn\'t work or the password is too weak.'**
  String get resetFailed;

  /// No description provided for @resetSent.
  ///
  /// In en, this message translates to:
  /// **'If an account exists, we sent an email.'**
  String get resetSent;

  /// No description provided for @chooseLanguageTitle.
  ///
  /// In en, this message translates to:
  /// **'Choose your language'**
  String get chooseLanguageTitle;

  /// No description provided for @continueLabel.
  ///
  /// In en, this message translates to:
  /// **'Continue'**
  String get continueLabel;

  /// No description provided for @notInYourLanguage.
  ///
  /// In en, this message translates to:
  /// **'Not in your language yet'**
  String get notInYourLanguage;

  /// No description provided for @exportData.
  ///
  /// In en, this message translates to:
  /// **'Export family data'**
  String get exportData;

  /// No description provided for @exportDataHelp.
  ///
  /// In en, this message translates to:
  /// **'Get a readable copy of your account, child profiles, consent records and learning data (progress, favourite questions and learning events).'**
  String get exportDataHelp;

  /// No description provided for @exportDataPrepare.
  ///
  /// In en, this message translates to:
  /// **'Prepare export'**
  String get exportDataPrepare;

  /// No description provided for @exportDataCopy.
  ///
  /// In en, this message translates to:
  /// **'Copy to clipboard'**
  String get exportDataCopy;

  /// No description provided for @exportDataCopied.
  ///
  /// In en, this message translates to:
  /// **'Copied.'**
  String get exportDataCopied;

  /// No description provided for @exportDataRetry.
  ///
  /// In en, this message translates to:
  /// **'Try again'**
  String get exportDataRetry;

  /// No description provided for @cancelDeletion.
  ///
  /// In en, this message translates to:
  /// **'Cancel account deletion'**
  String get cancelDeletion;

  /// No description provided for @cancelDeletionHelp.
  ///
  /// In en, this message translates to:
  /// **'Changed your mind? Keep your account if you asked to delete it in the last 30 days.'**
  String get cancelDeletionHelp;

  /// No description provided for @cancelDeletionDone.
  ///
  /// In en, this message translates to:
  /// **'Done. If a deletion was pending, it is cancelled and your account stays.'**
  String get cancelDeletionDone;

  /// No description provided for @cancelDeletionScheduled.
  ///
  /// In en, this message translates to:
  /// **'Your account is scheduled to be deleted on {date}. Tap to keep it.'**
  String cancelDeletionScheduled(DateTime date);

  /// No description provided for @exploreTitle.
  ///
  /// In en, this message translates to:
  /// **'What do you want to explore?'**
  String get exploreTitle;

  /// No description provided for @questionCount.
  ///
  /// In en, this message translates to:
  /// **'{count, plural, =1{1 question} other{{count} questions}}'**
  String questionCount(int count);

  /// No description provided for @noQuestionsInCategory.
  ///
  /// In en, this message translates to:
  /// **'No questions here yet.'**
  String get noQuestionsInCategory;

  /// No description provided for @needsFirstLoad.
  ///
  /// In en, this message translates to:
  /// **'Connect to the internet once so the questions can load.'**
  String get needsFirstLoad;

  /// No description provided for @loadFailed.
  ///
  /// In en, this message translates to:
  /// **'The questions could not be loaded right now.'**
  String get loadFailed;

  /// No description provided for @tryAgain.
  ///
  /// In en, this message translates to:
  /// **'Try again'**
  String get tryAgain;

  /// No description provided for @languageSwitchLabel.
  ///
  /// In en, this message translates to:
  /// **'Language of this question'**
  String get languageSwitchLabel;

  /// No description provided for @bilingualSetting.
  ///
  /// In en, this message translates to:
  /// **'Show both languages'**
  String get bilingualSetting;

  /// No description provided for @bilingualSettingHelp.
  ///
  /// In en, this message translates to:
  /// **'Lets a child see a question in two languages at once. Turn off to keep one language per question.'**
  String get bilingualSettingHelp;

  /// No description provided for @bothLanguages.
  ///
  /// In en, this message translates to:
  /// **'Both'**
  String get bothLanguages;

  /// No description provided for @layerSimple.
  ///
  /// In en, this message translates to:
  /// **'The simple story'**
  String get layerSimple;

  /// No description provided for @layerDeeper.
  ///
  /// In en, this message translates to:
  /// **'A bit deeper'**
  String get layerDeeper;

  /// No description provided for @layerBig.
  ///
  /// In en, this message translates to:
  /// **'The big picture'**
  String get layerBig;

  /// No description provided for @foldLayer.
  ///
  /// In en, this message translates to:
  /// **'Hide'**
  String get foldLayer;

  /// No description provided for @unfoldLayer.
  ///
  /// In en, this message translates to:
  /// **'Show'**
  String get unfoldLayer;

  /// No description provided for @wantMore.
  ///
  /// In en, this message translates to:
  /// **'Want to know even more?'**
  String get wantMore;

  /// No description provided for @layerSemantics.
  ///
  /// In en, this message translates to:
  /// **'Layer {n} of {total}: {label}'**
  String layerSemantics(int n, int total, String label);

  /// No description provided for @learningGoal.
  ///
  /// In en, this message translates to:
  /// **'What you will learn'**
  String get learningGoal;

  /// No description provided for @sourcesTitle.
  ///
  /// In en, this message translates to:
  /// **'Where this comes from'**
  String get sourcesTitle;

  /// No description provided for @relatedTitle.
  ///
  /// In en, this message translates to:
  /// **'More to explore'**
  String get relatedTitle;

  /// No description provided for @fallbackLabel.
  ///
  /// In en, this message translates to:
  /// **'Shown in {language}.'**
  String fallbackLabel(String language);

  /// No description provided for @lockedSemantics.
  ///
  /// In en, this message translates to:
  /// **'{title}, locked'**
  String lockedSemantics(String title);

  /// No description provided for @lockedDialogTitle.
  ///
  /// In en, this message translates to:
  /// **'Premium question'**
  String get lockedDialogTitle;

  /// No description provided for @lockedDialogBody.
  ///
  /// In en, this message translates to:
  /// **'This question is part of Premium. Ask a grown-up to take a look in the parent area.'**
  String get lockedDialogBody;

  /// No description provided for @closeLabel.
  ///
  /// In en, this message translates to:
  /// **'OK'**
  String get closeLabel;

  /// No description provided for @dailyTitle.
  ///
  /// In en, this message translates to:
  /// **'Question of the day'**
  String get dailyTitle;

  /// No description provided for @favoritesTitle.
  ///
  /// In en, this message translates to:
  /// **'My favourites'**
  String get favoritesTitle;

  /// No description provided for @progressTitle.
  ///
  /// In en, this message translates to:
  /// **'My progress'**
  String get progressTitle;

  /// No description provided for @addFavorite.
  ///
  /// In en, this message translates to:
  /// **'Add to favourites'**
  String get addFavorite;

  /// No description provided for @removeFavorite.
  ///
  /// In en, this message translates to:
  /// **'Remove from favourites'**
  String get removeFavorite;

  /// No description provided for @favoriteLimit.
  ///
  /// In en, this message translates to:
  /// **'You have a lot of favourites already. Remove one to add another.'**
  String get favoriteLimit;

  /// No description provided for @saveFailed.
  ///
  /// In en, this message translates to:
  /// **'That didn\'t work. Check your internet and try again.'**
  String get saveFailed;

  /// No description provided for @noFavorites.
  ///
  /// In en, this message translates to:
  /// **'No favourites yet. Tap the heart on a question to keep it here.'**
  String get noFavorites;

  /// No description provided for @favoritesLoadFailed.
  ///
  /// In en, this message translates to:
  /// **'Your favourites could not be loaded right now.'**
  String get favoritesLoadFailed;

  /// No description provided for @startQuiz.
  ///
  /// In en, this message translates to:
  /// **'Try a quiz'**
  String get startQuiz;

  /// No description provided for @quizTitle.
  ///
  /// In en, this message translates to:
  /// **'Quiz'**
  String get quizTitle;

  /// No description provided for @quizProgress.
  ///
  /// In en, this message translates to:
  /// **'Question {current} of {total}'**
  String quizProgress(int current, int total);

  /// No description provided for @quizCorrect.
  ///
  /// In en, this message translates to:
  /// **'That\'s right!'**
  String get quizCorrect;

  /// No description provided for @quizWrong.
  ///
  /// In en, this message translates to:
  /// **'Not quite. The right answer is: {answer}'**
  String quizWrong(String answer);

  /// No description provided for @quizNext.
  ///
  /// In en, this message translates to:
  /// **'Next'**
  String get quizNext;

  /// No description provided for @quizFinish.
  ///
  /// In en, this message translates to:
  /// **'See how I did'**
  String get quizFinish;

  /// No description provided for @quizResult.
  ///
  /// In en, this message translates to:
  /// **'You got {correct} of {total} right.'**
  String quizResult(int correct, int total);

  /// No description provided for @quizResultNote.
  ///
  /// In en, this message translates to:
  /// **'You can try as many times as you like.'**
  String get quizResultNote;

  /// No description provided for @quizTryAgain.
  ///
  /// In en, this message translates to:
  /// **'Try again'**
  String get quizTryAgain;

  /// No description provided for @quizBack.
  ///
  /// In en, this message translates to:
  /// **'Back to the question'**
  String get quizBack;

  /// No description provided for @progressExplored.
  ///
  /// In en, this message translates to:
  /// **'Questions explored'**
  String get progressExplored;

  /// No description provided for @progressQuizzes.
  ///
  /// In en, this message translates to:
  /// **'Quizzes finished'**
  String get progressQuizzes;

  /// No description provided for @progressCategories.
  ///
  /// In en, this message translates to:
  /// **'Categories explored'**
  String get progressCategories;

  /// No description provided for @progressFavorites.
  ///
  /// In en, this message translates to:
  /// **'Favourites'**
  String get progressFavorites;

  /// No description provided for @progressByCategory.
  ///
  /// In en, this message translates to:
  /// **'By category'**
  String get progressByCategory;

  /// No description provided for @categoryProgress.
  ///
  /// In en, this message translates to:
  /// **'{done} of {total}'**
  String categoryProgress(int done, int total);

  /// No description provided for @progressQuizSection.
  ///
  /// In en, this message translates to:
  /// **'My quiz scores'**
  String get progressQuizSection;

  /// No description provided for @quizBestLast.
  ///
  /// In en, this message translates to:
  /// **'Best: {best} of {total} · Last: {latest} of {total}'**
  String quizBestLast(int best, int latest, int total);

  /// No description provided for @progressEmpty.
  ///
  /// In en, this message translates to:
  /// **'Nothing here yet. Open a question to start exploring!'**
  String get progressEmpty;

  /// No description provided for @progressLoadFailed.
  ///
  /// In en, this message translates to:
  /// **'Your progress could not be loaded right now.'**
  String get progressLoadFailed;

  /// No description provided for @searchHint.
  ///
  /// In en, this message translates to:
  /// **'Search questions'**
  String get searchHint;

  /// No description provided for @searchClear.
  ///
  /// In en, this message translates to:
  /// **'Clear'**
  String get searchClear;

  /// No description provided for @searchPrompt.
  ///
  /// In en, this message translates to:
  /// **'Type a word to find questions. Latin or Cyrillic letters both work.'**
  String get searchPrompt;

  /// No description provided for @searchNoResults.
  ///
  /// In en, this message translates to:
  /// **'No questions found. Try another word.'**
  String get searchNoResults;

  /// No description provided for @reportProblem.
  ///
  /// In en, this message translates to:
  /// **'Report a problem'**
  String get reportProblem;

  /// No description provided for @reportTitle.
  ///
  /// In en, this message translates to:
  /// **'What is wrong?'**
  String get reportTitle;

  /// No description provided for @reportReasonWrongFact.
  ///
  /// In en, this message translates to:
  /// **'Something is not true'**
  String get reportReasonWrongFact;

  /// No description provided for @reportReasonUnclear.
  ///
  /// In en, this message translates to:
  /// **'I do not understand it'**
  String get reportReasonUnclear;

  /// No description provided for @reportReasonTypo.
  ///
  /// In en, this message translates to:
  /// **'A word is wrong or has a typo'**
  String get reportReasonTypo;

  /// No description provided for @reportReasonQuiz.
  ///
  /// In en, this message translates to:
  /// **'The quiz answer is wrong'**
  String get reportReasonQuiz;

  /// No description provided for @reportReasonInappropriate.
  ///
  /// In en, this message translates to:
  /// **'It is not right for kids'**
  String get reportReasonInappropriate;

  /// No description provided for @reportReasonOther.
  ///
  /// In en, this message translates to:
  /// **'Something else'**
  String get reportReasonOther;

  /// No description provided for @reportSent.
  ///
  /// In en, this message translates to:
  /// **'Thank you! We will have a look.'**
  String get reportSent;

  /// No description provided for @reportRateLimited.
  ///
  /// In en, this message translates to:
  /// **'You have sent a lot of reports. Please try again later.'**
  String get reportRateLimited;

  /// No description provided for @reportFailed.
  ///
  /// In en, this message translates to:
  /// **'That didn\'t work. Check your internet and try again.'**
  String get reportFailed;

  /// No description provided for @reportPickerButton.
  ///
  /// In en, this message translates to:
  /// **'Report a problem with a question'**
  String get reportPickerButton;

  /// No description provided for @reportPickerTitle.
  ///
  /// In en, this message translates to:
  /// **'Report a problem'**
  String get reportPickerTitle;

  /// No description provided for @reportPickerSearchHint.
  ///
  /// In en, this message translates to:
  /// **'Search opened questions'**
  String get reportPickerSearchHint;

  /// No description provided for @reportPickerEmpty.
  ///
  /// In en, this message translates to:
  /// **'Nothing to report yet: this child has not opened a question.'**
  String get reportPickerEmpty;

  /// No description provided for @reportPickerNoMatch.
  ///
  /// In en, this message translates to:
  /// **'No opened question matches.'**
  String get reportPickerNoMatch;

  /// No description provided for @reportPickerUnavailable.
  ///
  /// In en, this message translates to:
  /// **'The questions could not be loaded. Check your internet and try again.'**
  String get reportPickerUnavailable;

  /// No description provided for @reportPickerReported.
  ///
  /// In en, this message translates to:
  /// **'Reported'**
  String get reportPickerReported;

  /// No description provided for @reportPickerLastOpened.
  ///
  /// In en, this message translates to:
  /// **'Last opened: {date}'**
  String reportPickerLastOpened(String date);

  /// No description provided for @dashboardTitle.
  ///
  /// In en, this message translates to:
  /// **'Family dashboard'**
  String get dashboardTitle;

  /// No description provided for @dashboardPeriodWeek.
  ///
  /// In en, this message translates to:
  /// **'7 days'**
  String get dashboardPeriodWeek;

  /// No description provided for @dashboardPeriodMonth.
  ///
  /// In en, this message translates to:
  /// **'30 days'**
  String get dashboardPeriodMonth;

  /// No description provided for @dashboardPeriodAll.
  ///
  /// In en, this message translates to:
  /// **'All time'**
  String get dashboardPeriodAll;

  /// No description provided for @dashboardLastActivity.
  ///
  /// In en, this message translates to:
  /// **'Last activity: {date}'**
  String dashboardLastActivity(String date);

  /// No description provided for @dashboardNoActivityYet.
  ///
  /// In en, this message translates to:
  /// **'No activity yet.'**
  String get dashboardNoActivityYet;

  /// No description provided for @dashboardEmpty.
  ///
  /// In en, this message translates to:
  /// **'Nothing explored in this period.'**
  String get dashboardEmpty;

  /// No description provided for @dashboardRecentFavorites.
  ///
  /// In en, this message translates to:
  /// **'Recent favourites'**
  String get dashboardRecentFavorites;

  /// No description provided for @dashboardNoFavorites.
  ///
  /// In en, this message translates to:
  /// **'No favourites yet.'**
  String get dashboardNoFavorites;

  /// No description provided for @dashboardRecentQuizzes.
  ///
  /// In en, this message translates to:
  /// **'Recent quizzes'**
  String get dashboardRecentQuizzes;

  /// No description provided for @dashboardNoQuizzes.
  ///
  /// In en, this message translates to:
  /// **'No quizzes in this period.'**
  String get dashboardNoQuizzes;

  /// No description provided for @dashboardQuizScore.
  ///
  /// In en, this message translates to:
  /// **'{correct} of {total}'**
  String dashboardQuizScore(int correct, int total);

  /// No description provided for @dashboardLoadFailed.
  ///
  /// In en, this message translates to:
  /// **'This child\'s activity could not be loaded.'**
  String get dashboardLoadFailed;

  /// No description provided for @dashboardAccountSection.
  ///
  /// In en, this message translates to:
  /// **'Account and data'**
  String get dashboardAccountSection;

  /// No description provided for @dashboardAccountSettings.
  ///
  /// In en, this message translates to:
  /// **'Account settings and deletion'**
  String get dashboardAccountSettings;

  /// No description provided for @confirmingEmail.
  ///
  /// In en, this message translates to:
  /// **'Confirming your email…'**
  String get confirmingEmail;

  /// No description provided for @goToSignIn.
  ///
  /// In en, this message translates to:
  /// **'Go to sign in'**
  String get goToSignIn;

  /// No description provided for @linkIncomplete.
  ///
  /// In en, this message translates to:
  /// **'This link is incomplete. Open the link from the email again, or request a new one.'**
  String get linkIncomplete;

  /// No description provided for @resetLinkIntro.
  ///
  /// In en, this message translates to:
  /// **'Choose a new password for {email}.'**
  String resetLinkIntro(String email);

  /// No description provided for @exportDataDownload.
  ///
  /// In en, this message translates to:
  /// **'Download file'**
  String get exportDataDownload;

  /// No description provided for @exportDataDownloaded.
  ///
  /// In en, this message translates to:
  /// **'Download started.'**
  String get exportDataDownloaded;

  /// No description provided for @portalChildNote.
  ///
  /// In en, this message translates to:
  /// **'Learning for children happens in the mobile app. Here you manage the account and the child profiles.'**
  String get portalChildNote;

  /// No description provided for @portalManageProfiles.
  ///
  /// In en, this message translates to:
  /// **'Child profiles'**
  String get portalManageProfiles;

  /// No description provided for @dashboardPeriodGroup.
  ///
  /// In en, this message translates to:
  /// **'Show activity for'**
  String get dashboardPeriodGroup;

  /// No description provided for @dashboardLoading.
  ///
  /// In en, this message translates to:
  /// **'Loading activity'**
  String get dashboardLoading;
}

class _AppLocalizationsDelegate
    extends LocalizationsDelegate<AppLocalizations> {
  const _AppLocalizationsDelegate();

  @override
  Future<AppLocalizations> load(Locale locale) {
    return SynchronousFuture<AppLocalizations>(lookupAppLocalizations(locale));
  }

  @override
  bool isSupported(Locale locale) =>
      <String>['en', 'mk'].contains(locale.languageCode);

  @override
  bool shouldReload(_AppLocalizationsDelegate old) => false;
}

AppLocalizations lookupAppLocalizations(Locale locale) {
  // Lookup logic when only language code is specified.
  switch (locale.languageCode) {
    case 'en':
      return AppLocalizationsEn();
    case 'mk':
      return AppLocalizationsMk();
  }

  throw FlutterError(
    'AppLocalizations.delegate failed to load unsupported locale "$locale". This is likely '
    'an issue with the localizations generation tool. Please file an issue '
    'on GitHub with a reproducible sample app and the gen-l10n configuration '
    'that was used.',
  );
}
