import 'package:flutter/foundation.dart' show LicenseEntryWithLineBreaks, LicenseRegistry;
import 'package:flutter/services.dart' show rootBundle;

/// Lists the bundled Nunito font and its SIL Open Font Licence on the standard Flutter licences page (DP-C2 requires the
/// licence to ship with the app). The text is read from the bundled asset only when the licences page is opened.
void registerFontLicences() {
  LicenseRegistry.addLicense(() async* {
    yield LicenseEntryWithLineBreaks(const ['Nunito (font)'], await rootBundle.loadString('assets/fonts/Nunito-OFL.txt'));
  });
}
