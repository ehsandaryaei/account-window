# Privacy

AccountWindow has no telemetry, analytics, or account credential service. At startup and when you select Check for updates, AccountWindow requests the public release list from GitHub without sending account or profile data. Download and release notes links open in your browser. Starting the installed native app can trigger that app's normal network behavior.

The application reads each selected profile's local login file to show its saved identity and prevent a different account being substituted unnoticed. Credentials remain local and are passed to neither the UI nor diagnostic exports. No password is requested by AccountWindow.

Before a new native launch, login/config recovery copies may be written locally under `%LOCALAPPDATA%\AccountWindow\Backups`. These contain credentials and use a restricted Windows ACL. Keep them private. They are never included in the repository or release archive. No native credentials are copied during profile-reference import.

Redacted diagnostic exports contain app version, timestamp, profile/window counts, framework version and whether a native executable was found. They exclude emails, names, account IDs, local paths, login tokens, chat text and raw logs. Review exports before posting them.

Chat archive reads the conversation files from a ChatGPT export ZIP you choose. Search, preview, and saving selected chats run locally. The saved JSON includes the selected conversation records and can contain sensitive text. Keep it private and attach it only from the intended destination account.

To remove AccountWindow, close its controller and remove the portable installation. Removing the controller does not remove original or newly-created native profiles. Manage those local files deliberately and preserve required backups.
