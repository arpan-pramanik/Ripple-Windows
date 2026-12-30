# The desktop and the engine read the same list. Only IDs cross the boundary.
function Get-Choices {
@'
extensions|Explorer|Show file extensions|See the full name, including .exe and .pdf.|Explorer\Advanced|HideFileExt|0|0
hidden|Explorer|Show hidden items|Reveal hidden files and folders. Protected system files stay hidden.|Explorer\Advanced|Hidden|1|0
thispc|Explorer|Open This PC first|Start in your drives instead of Home.|Explorer\Advanced|LaunchTo|1|0
fullpath|Explorer|Full path in title bar|See where a folder lives without opening the address bar.|Explorer\CabinetState|FullPath|1|0
folders|Explorer|Separate folder windows|Run folder windows separately from the desktop shell.|Explorer\Advanced|SeparateProcess|1|0
checks|Explorer|Selection checkboxes|Use checkboxes to pick multiple files.|Explorer\Advanced|AutoCheckSelect|1|0
compact|Explorer|Compact spacing|Fit more files into each window.|Explorer\Advanced|UseCompactMode|1|22000
providers|Explorer|Hide sync suggestions|Stop provider promotions in File Explorer.|Explorer\Advanced|ShowSyncProviderNotifications|0|0
drive|Explorer|Show drive letters|Display drive letters next to volume names.|Explorer|ShowDriveLettersFirst|0|0
recent|Explorer|Hide recent files|Keep recently opened files off Home.|Explorer|ShowRecent|0|0
frequent|Explorer|Hide frequent folders|Stop listing your most visited folders on Home.|Explorer|ShowFrequent|0|0
left|Taskbar|Align icons left|Move the Start button and pinned apps to the left.|Explorer\Advanced|TaskbarAl|0|22000
view|Taskbar|Hide Task View|Keep the Win + Tab shortcut available.|Explorer\Advanced|ShowTaskViewButton|0|0
badges|Taskbar|Hide badges|Remove unread counts from app icons.|Explorer\Advanced|TaskbarBadges|0|0
clock|Taskbar|Show seconds|Show seconds in the taskbar clock. May use more power.|Explorer\Advanced|ShowSecondsInSystemClock|1|22621
bars|Taskbar|One taskbar|Show the taskbar only on the main display.|Explorer\Advanced|MMTaskbarEnabled|0|0
search|Taskbar|Hide Search|Use Win + S instead of the taskbar search box.|Search|SearchboxTaskbarMode|0|0
desktop|Taskbar|Show desktop corner|Click the far edge of the taskbar to reveal the desktop.|Explorer\Advanced|TaskbarSd|1|22000
tracking|Start|Stop tracking app launches|Stop building a list of your most used apps.|Explorer\Advanced|Start_TrackProgs|0|0
documents|Start|Hide recently opened items|Also affects jump lists in the taskbar.|Explorer\Advanced|Start_TrackDocs|0|0
pins|Start|More space for pins|Show another row of pinned apps on supported builds.|Explorer\Advanced|Start_Layout|1|22621
recommend|Start|Hide Start promotions|Reduce suggested apps and recommendations.|Explorer\Advanced|Start_IrisRecommendations|0|22621
accent|Colors|Accent on title bars|Use your Windows accent color on supported windows.|HKCU:Software\Microsoft\Windows\DWM|ColorPrevalence|1|0
darkapps|Colors|Dark app windows|Use dark mode in apps that follow Windows.|Themes\Personalize|AppsUseLightTheme|0|0
darkshell|Colors|Dark taskbar and Start|Switch Windows surfaces to dark mode.|Themes\Personalize|SystemUsesLightTheme|0|0
ads|Privacy|Turn off advertising ID|Limit personalized ads in apps that use the Windows ID.|AdvertisingInfo|Enabled|0|0
language|Privacy|Keep language preferences private|Stop websites reading the Windows language list.|HKCU:Control Panel\International\User Profile|HttpAcceptLanguageOptOut|1|0
clipboard|Privacy|Turn off clipboard history|Keep only the last item you copied.|HKCU:Software\Microsoft\Clipboard|EnableClipboardHistory|0|0
cloud|Privacy|Stop clipboard sync|Keep copied items on this PC.|HKCU:Software\Microsoft\Clipboard|EnableCloudClipboard|0|0
locktips|Privacy|Hide lock screen tips|Remove facts and suggestions from the lock screen.|ContentDeliveryManager|RotatingLockScreenOverlayEnabled|0|0
tailor|Privacy|Hide setup reminders|Skip reminders to finish setting up the PC.|UserProfileEngagement|ScoobeSystemSettingEnabled|0|0
gamemode|Gaming|Use Game Mode|Let Windows prioritize the game you are playing.|HKCU:Software\Microsoft\GameBar|AutoGameModeEnabled|1|0
controller|Gaming|Keep the controller button free|Stop the Xbox button from opening Game Bar.|HKCU:Software\Microsoft\GameBar|UseNexusForGameBarEnabled|0|0
effects|Performance|Favor performance|Choose the performance preset for desktop visual effects.|Explorer\VisualEffects|VisualFXSetting|2|0
animations|Performance|Stop taskbar animations|Reduce motion when opening and switching windows.|Explorer\Advanced|TaskbarAnimations|0|0
previews|Performance|Use icons instead of thumbnails|Skip generating picture previews in Explorer.|Explorer\Advanced|IconsOnly|1|0
notifications|Notifications|Mute app banners|Stop toast notifications for this Windows account.|PushNotifications|ToastEnabled|0|0
lockalerts|Notifications|Hide lock screen notifications|Keep your notifications off the lock screen.|HKCU:Software\Microsoft\Windows\CurrentVersion\Notifications\Settings|NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK|0|0
sounds|Sound|Mute notification sounds|Keep banners without the alert tone.|Notifications\Settings|NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND|0|0
'@
}
function Update-Choices {
    $hive = [Microsoft.Win32.Registry]::CurrentUser
    $backupPath = 'Software\WindowsTune\SavedPreferencesV1'
    foreach($row in ((Get-Choices) -split '\r?\n')){
        $v=$row.Split('|')
        if ($v.Length -ne 8) {continue}
        if (!$Undo -and ($v[0] -notin $plan.choices -or $build -lt [int]$v[7])) {continue}
        $path=if ($v[4].StartsWith('HKCU:')) {$v[4].Substring(5)} else {'Software\Microsoft\Windows\CurrentVersion\'+$v[4]}
        Set-Preference $path $v[5] ([int]$v[6])
    }
}
