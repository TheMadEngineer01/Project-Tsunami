# Project Tsunami 5.1.0 · Player guide

**The Mad Engineer**  
For Torment: Tides of Numenera 1.1.0 on Windows x64

Open The Last Castoff’s Toolkit at the main menu or during play. Press **Ctrl+F10** with BepInEx alone or **Ctrl+Alt+F9** with Unity Mod Manager (UMM) or Coexistence. Use left Alt. On a supported controller, press **both bumpers together**. For emergency access, leave text entry and press **Ctrl+Shift+F10**. Choose **Help** for a hint about the current tab.

**Before making a gameplay change, create a separate manual save and keep it.** For a Crisis, use a save from before the encounter. Keep a copy of your expanded-party saves before changing the party limit. The panel does not make a checkpoint for you. Let nearby conversations finish before reloading. A rapid reload at a conversation trigger produced an error during testing. The save still loaded.

| What you change | When it takes effect | How to undo it |
| --- | --- | --- |
| Panel layout, shortcut, language or text size | When you adjust the control | Change it back in **Settings**. **Reset interface** restores the standard layout, sizing and opacity. Restore the menu key separately on **Shortcuts**. |
| **Party**, **Convergence** or **Echoes** options | After **Save settings** and a full game restart | Choose **Discard changes** before saving, or restore your previous settings and restart. |
| **Allow both Wayward quests** | At the next eligible conversation after confirmation | Turn it off in **Story** to stop new offers. An earlier save can restore prior quest progress. |
| A gameplay profile | After reviewing the differences, choosing **Save settings** and restarting | Import your earlier profile and restart. |
| A confirmed **Toolkit** action | Immediately in the current game | Restore an interface option directly. For gameplay changes, reload your separate save. Consequences can persist if you save afterward. |

Closing the panel cancels an open Toolkit review. It does not reverse a confirmed action or discard pending module settings. Removing the mod cannot undo changes already recorded in a save.

## Checkpoints and character identity

In Settings, **Require manual save for reviewed edits** makes a review wait for verification. Save first in Torment. During review enter the manual slot name without .ttn, then verify it. The Toolkit checks the native header list, current area, compatible version, character gender, file time and a hash of the file. It checks the hash again on confirmation. Automatic and quick slots are excluded. This cannot prove that a save belongs to the same playthrough or that it will load. Verify it in the game's Load screen. If verification fails, keep the prior slot, wait for disk activity to finish, and create a separate ordinary save. A required checkpoint can block a Crisis edit because saving is unavailable. This guard covers reviews. It does not back up the game or intercept normal gameplay or automated events.

Match the name and short identifier before spending XP. PC indicates the Last Castoff. The party and its identity are checked again before applying. After changing the roster, search again. A pool balance can fall when spent, while native growth affects its maximum. An effect can change effective Edge without changing the base. Training costs XP once. Profiles never replay spent points.

## Finding your way around

| Task | Keyboard and mouse | Controller |
| --- | --- | --- |
| Open or close the panel | **Ctrl+F10** with BepInEx alone, **Ctrl+Alt+F9** with UMM or Coexistence, or your custom shortcut | Press both bumpers together |
| Change tabs | Click a tab, or use **Tab** and **Shift+Tab** | Either bumper or D-pad left/right |
| Highlight a control | **↑** or **↓** | Stick or D-pad up/down |
| Activate the highlighted control | Click it or press **Enter** | The game’s **Confirm** button, usually **A** or **Cross** |
| Close the panel | **Esc** or **Close** | The game’s **Cancel** button, usually **B** or **Circle** |

Release the stick or D-pad between steps. The panel follows the controller selected by the game. D-pad navigation needs the game’s secondary axes on controller slots 1–5. If the D-pad does not respond, try the stick and bumpers. Use a keyboard for free-text searches and profile names. The on-screen **−** and **+** controls let you change numbers with a controller.

Drag the title bar to move the panel. Double-click it to expand or restore. Drag the lower right corner to resize. Scroll to reach controls below the visible area. Open **Overview** to see the version, active loader and current shortcut. **Diagnostics** shows up to 48 recent events, newest first. **Clear panel log** clears that list only. Loader logs remain available.

### Readability and shortcuts

Open **Settings**. To enlarge supported text in the journal, conversations and tooltips, adjust **In-game reading size**. To make all panel controls bigger, adjust **Interface scale**. If the window gets crowded on a small screen, reduce its dimensions or its text size. The panel also shrinks to fit the available display.

When you enlarge the native HUD above 100%, opening inventory temporarily limits its scale to 100% to keep the portrait strip in view. Close inventory to resume the selected zoom. In larger parties, scroll through the portraits to reach later members. Close any open mod manager dialog first to return pointer control to the game.

| Control | Range or effect |
| --- | --- |
| **Panel opacity** | 35–100%. Drag the slider, or use 5 percentage point steps. |
| **Width** and **Height** | Width 680–1,700 in steps of 50. Height 490–1,150 in steps of 40. These are layout units before display scaling. |
| **Panel text** | 13–23 in steps of 1. |
| **In-game reading size** | 100–135% in 5 percentage point steps. Applies to supported conversation, journal and tooltip text. Other labels may keep their original size. |
| **Interface scale** | 80–130% in 10 percentage point steps. |
| **Steam Deck preset** | Requests 920 × 650, panel text 18, reading size 115% and interface scale 100%. It leaves your shortcut and opacity alone. |
| **Reset interface** | Restores a centered, screen-dependent window, panel text 18, reading size 100%, interface scale 100%, and full opacity. Your keys are preserved. |
| **Panel shortcut** | Cycle through available shortcuts. UMM reserves **Ctrl+F10** whenever it hosts the Toolkit. Use **Shortcuts** to choose your own combination. |

Wait for the conversation to finish scrolling before changing reading size. If the game is still printing, a partial page is waiting for input or the list exceeds 256 entries, wait or choose the size outside the conversation. Returning to 100% restores the normal line spacing. The Toolkit tries to retain the same visible entry and relative position inside it. A word can move when a line wraps.

### Shortcuts, pins and search

Valid custom shortcuts carry over. If UMM is active, the Toolkit automatically replaces a previous **Ctrl+F10** menu binding and leaves UMM unchanged. **Overview** shows your active shortcut. An automatic fallback leaves the saved preference intact. Choose a different key or reset to save the change. If the preferred default is occupied, reset selects the next free preset. When using emergency access with UMM, release F10 before releasing Shift to avoid opening both windows.

On **Shortcuts** select a binding and press the desired combination. Use F1–F12 or a modified letter or digit, with Ctrl, left Alt and Shift. Keep right Alt and Windows shortcuts for the operating system. **Esc** cancels capture. Clear a page binding to disable it. **Restore default shortcut** resets only the menu binding for your current loader. Page keys open pages during ordinary exploration. They cannot spend XP or confirm changes. Leave text entry before using shortcuts. The Toolkit rejects recognized conflicts. It cannot detect every third-party shortcut. See [external recovery](INSTALL.md).

On a gameplay page choose **Pin**. The shortcut on Overview follows the selected language. Use **Unpin** to remove it. **Search all** accepts two or more characters and groups results by page. Expand groups or pick a specific result. Use the arrows to browse 12 results per page. Each searchable view returns up to 64 matches. Use an exact ID to narrow the results. Some features appear only as page links. Item results show current quantities and origins when opened. The directory never grants an item or commits an edit. Missing, changing and ambiguous matches require a fresh selection. The directory reads the active game only. It cannot load another map.

### Language

Select **Use game language** or choose English, French, German, Spanish (Spain), Polish or Russian. You can also select an installed community language. A panel language change leaves the game's voice and dialogue settings alone. Names drawn from the current game can therefore appear in a different language from the panel.

Missing or invalid entries fall back to English. If a community language disappears, check **Diagnostics**, restore its XML file with the game closed and restart. See `COMMUNITY_TRANSLATIONS.md` beside this guide for naming rules and translation instructions.

## Five parts of one panel

| Module | What you can do |
| --- | --- |
| **Tideforge** | Check loading and startup information. Core diagnostic settings are read-only in the panel. |
| **Wellspring** | Use the shared interface, gameplay Toolkit, saved preferences and profiles. |
| **Tides Unbound** | Under **Party**, enable expansion and choose **4–8** active members, including the main character. A limit of 4 uses the original capacity. Recruit companions in play. |
| **Convergence** | Keep the two named companions together when choosing one. An explicit choice to dismiss both still applies. This switch concerns companions, independently of your mod loader. |
| **Echoes of the Ninth World** | Under **Echoes**, choose individual companion comment, reaction and follow-up fixes. They use conversations found in your installed game and respect the current scene, eligible speakers, story conditions and prior choices. |

**Reducing a party limit.** Keep the larger limit active while you dismiss enough companions in the game. Save the smaller roster in a new slot, preserve the old save, then lower the limit and restart. Restore the larger configuration before loading a save that needs it.

**Adjusting banter.** Enable companion banter timing in **Echoes**. The random interval and idle delay each accept **0.50–1.00** in steps of **0.05**. A value of 1.00 keeps the original timing. At 0.75, the corresponding wait is three quarters of its normal length. A shorter wait cannot create an eligible exchange. If you want to revisit a conversation, use a save from before it took place.

### Named gameplay profiles

1. Save or discard pending module changes. Open **Profiles**. For a recovery copy, export your current settings before importing a different profile.
2. Enter a new name such as `Exploration 8` and select **Export**. Use 1–32 letters, digits, spaces, underscores or hyphens. Avoid leading hyphens, leading or trailing spaces and reserved device names. An existing file is never overwritten.
3. To import, put the complete `.tsunami` file in the active configuration’s **Profiles** folder. Choose **Refresh list** and then **Review import** beside its name.
4. Review each difference, especially the party limit. Choose **Cancel** or **Save settings**, then restart the game to activate saved changes. If the settings already match, there is nothing to save.

Profiles contain saved gameplay options. They exclude character and quest state, inventory, temporary XP scaling, screen layout, language, shortcuts and protected core settings. A profile cannot recover a character. Use an intact 2.0 or 5.0 export if an import is rejected. Incomplete, duplicate, unknown or invalid entries are refused.

## Making a Toolkit change

1. Load your save and wait for movement, conversations, tutorials and transitions to finish. Close other game windows. Opening the panel does not guarantee that the game has paused.
2. Choose a page in the left column. Tab and Shift+Tab or D-pad left/right cycle through pages. The 27 gameplay pages share selection and review controls.
3. Select **Search** with an empty field to browse, or enter up to 80 characters. **Clear** runs a fresh, unfiltered search. Searches ignore case. Where a local identifier is supported, an exact match has priority. Results appear eight per page. Use the lower arrows to turn pages. Narrow the search if you reach the 64-entry limit.
4. Select a row to inspect it. A trailing **›** marks a possible change. Enter a different whole number within the displayed range using digits only, or adjust with **−** and **+**. A fixed action has a single proposed value and no editable field.
5. Choose **Review change**. Check the target, current value, proposed value, effect and recovery instructions. Select **Cancel** to revise the proposal or **Confirm change** to apply it once. Select **Search** again for fresh values.

**Enter the desired total.** If you have 12 shins and want five more, enter `17`. If a one-time action shows 0 → 1, confirmation asks the game to perform that action once. It does not guarantee a particular outcome.

Most edits require a stable exploration scene, a living, idle character and a game state that allows saving. Use the Toolkit only for inspection in Trial of Iron. Reviewed character and inventory edits are blocked. Existing module settings can still affect play. During a Crisis, use the Crisis section. A missing or unavailable row can mean that the target is protected, a prerequisite is missing or the game cannot safely verify the change.

### 1. Character • The Last Castoff

- **Shins** sets the shared party balance. Change it by up to 100,000 in either direction per confirmation, within 0–2,147,483,647. The balance can affect purchases and story checks.
- **Unspent XP** can increase an eligible character’s balance up to the next ordinary advancement cost, 180 XP. The lowest target is the current balance plus one. If the character can already advance or has a pending free choice, resolve that in the game. Awarding XP does not spend it. Close any advancement tutorial and search again.
- **Might, Speed and Intellect pools** show the current and maximum values, Edge, available and maximum Effort and, where relevant, the first Effort cost. Set a pool to a different value from **1 through its current maximum**. Spending a pool’s final point is blocked. A lower balance affects which abilities and checks you can afford.

### 2. Training • Stat Pools

Select an eligible party member and choose **one** advancement. Review the XP cost and remaining balance. A normal advancement costs 180 XP. The game uses four advances per tier and six tiers. The Toolkit handles eligible mid-tier choices only. Complete tier changes, free advances and other pending choices in the normal advancement screen.

- **Edge** adds 1 to one available stat’s base Edge.
- **Effort** adds 1 to base maximum Effort.
- **Pool** lists complete allocations. Select the row with the desired split across the three stats. Each split spends the full available increase and respects each stat’s limit. The panel handles allocations of 1–8 points.
- **Skill** advances one available skill by one rank, up to the game’s specialization limit.

After spending XP, search again. The next set of available choices may have changed.

### 3. Abilities

Search a character’s visible abilities by name or local identifier. A character who can train may have an eligible, known ability that can improve by one rank. This costs one available advancement. Abilities already at their training cap, hidden abilities and choices requiring a separate progression step cannot be granted here. For a current recovery timer, see **Crisis**.

### 4. Inventory • direct editor

Search for the item name, type or local identifier. The number is the **target quantity in the main character’s pack**. Ordinary supported stacks accept **0–99**. Equipment and usable items, including cyphers, accept **0 or 1**. Increasing a quantity adds the difference. Decreasing it removes the difference. Zero removes that entry.

Keep a free slot for a new item. Stay below the character’s cypher limit before acquiring another cypher. The game may keep a cypher in a separate slot. Gear which could be automatically equipped can be unavailable. The Toolkit excludes protected quest items, artifacts, oddities, bound or ambiguous items, unsupported types, split stacks and items tied to another party member, equipment set or quick slot. Inspect the party’s equipment first if a familiar item is locked.

### 5. Item sources

This section is read-only. Search the catalogue to see up to five observed sources per item, such as stock at a visible merchant, a revealed container you have opened, a loot bag or the party’s quest inventory. **Unknown** means there is no usable local observation. It says nothing about whether you can obtain the item later. Sources can change. Searching here neither rolls drops nor changes stock.

### 6. Tides

Select one Tide and raise or lower it by **one to three points** using the bounded slider or the − and + buttons. **Reset** cancels the draft. **Review changes** leads to a separate confirmation. The value cannot fall below zero. The panel marks dominant Tides. Even a small change can affect dominance, companion reactions and later story choices. Reload your checkpoint to undo consequences that have already occurred.

### 7. Crisis

Wait for the current, living player-controlled actor’s turn. Finish any queued action first. The panel checks the round, actor and remaining resources again at confirmation.

| Control | Eligible change |
| --- | --- |
| **Actions left** | Add 1 action when 0–7 remain. At 8 or more the count is read-only. |
| **Move actions left** | Add 1 move when 0–7 remain and the active movement system supports an increase in distance. The game still sets range and costs. |
| **Health** | Raise current health by at least 1, up to the current maximum. Defeated characters cannot be revived here. |
| **Cooldown** | Clear a currently running round or Crisis recovery timer on an eligible active ability owned by the actor. The timer changes from 1 to 0. Item-granted abilities, active uses and exhausted usage caps are excluded. |

Additional actions expire with the turn. Clearing a timer preserves spent uses, charges, action requirements and pool costs. The panel does not take or end the actor’s turn for you.

### 8. Map

**Reveal current area** asks the game to reveal the current map. It can change saved exploration and discovery. It does not authorize travel to unvisited places.

**Travel locally** appears only for a qualifying visited, visible landmark in the current area, roughly **3–18 game units** away horizontally. Landmarks flagged as already visited by default are excluded. It aims to stop the leader about **1.5 units** short and shift the whole party together. Each member must be idle, with a direct, walkable path and a clear destination. Obstructions, triggers, other characters, uneven terrain or too little space for the group can prevent travel. Movement can trigger events. Markers attached to moving characters are excluded. **Experimental.** Keep a separate checkpoint. Some landmarks have no suitable approach for a full party. If the engine interrupts a move, some companions can move before the Toolkit reports a fault. Stop and reload your separate checkpoint before continuing. Do not save over it.

Other visited areas are listed for reference. Use ordinary exits and transitions to change areas.

### 9. Quests

Inspect active, completed and failed quests. **Recheck eligibility** asks the game to evaluate an eligible active quest once. If the existing conditions are satisfied, an objective or quest can advance with its usual consequences. If nothing changes, continue playing and meet the missing conditions. This action cannot choose an outcome, force a completion or reset a failed quest.

### 10. Globals

Search by the local variable name to inspect current integer values. This page is read-only because a direct write could trigger a script or bypass a story condition. Use the quest journal and **Quests** to investigate progress.

### 11. World • local services

| Control | What to expect |
| --- | --- |
| **Difficulty display** | Choose **0** for Simple, **1** for Percent or **2** for d20. This changes the stored display option. The game may ignore it on screen. |
| **Base difficulty by tier** | Inspect the five stage-dependent values from very easy through very hard. Overall difficulty and challenge rules stay under game control. |
| **Replenish merchant stock** | Stand within **8 game units** of a visible, initialized merchant, close the trade window and search again. Review the current stock count and eligible rolls. Confirmation rolls once per eligible group, up to **32 groups**, for missing ordinary goods. Existing goods, sold items and funds stay in place. A roll may add nothing. New stock may persist in a save. |
| **Achievement status** | Check local manager availability and reported Steam integration. These indicators cannot establish eligibility or award delivery. There is no unlock, reset or platform override. |
| **Highlight interactables in a Crisis** | During exploration, set **0** for off or **1** for on. Restore the earlier setting here or in the game options. |
| **Visible-area trap triggers** | Inspect a count of visible-area generic triggers. This cannot identify every trap or detect, disarm or activate one. |
| **Scripted XP awards (%)** | Set **50–300%** when available. This scales future supported positive player and party script awards of 1–100,000 XP, rounded to the nearest whole point with a minimum of 1. For example, 125% turns a 40 XP award into 50. Set **100%** for normal awards. Returning to the main menu resets the multiplier. XP already earned remains in the save. |

Replenishment needs a valid merchant inventory, enough capacity, supported stock groups and at least one missing eligible item. It does not refresh protected goods or guarantee a particular item. A merchant with nothing eligible remains read-only. The XP multiplier does not change the cost of training or retroactively recalculate XP.

## Items, loot and equipment

Make a separate manual save before editing inventory, especially before a bulk change or a sale. Load the party, open the Toolkit, and scroll the side menu to the page you need. Choose **Refresh list** after changing a filter or target. Select a row, choose a value, then use **Review change** and **Confirm change**. Use **Cancel** to back out. If the manual save check is enabled, enter a save slot from this area without the `.ttn` extension and verify it first.

### Item catalog

1. Choose **Index installed items**. The scan runs in small steps. Refresh to see progress. **Search descriptions** starts a new scan with descriptions included. Search by display name or exact item ID. A local definition alone does not establish where an item can be found. Check the separate ordinary, quest and observed-instance fields. A possible merchant listing can exist even if the merchant has no copy today. Inaccessible and cut status stay unknown without evidence. The catalog never infers either from an empty search.
2. Select **Recipient** and check the character and slot. A single item’s value is the **final quantity** in that bag. Zero removes eligible units. Quest items, equipped gear and ambiguous copies may be locked.
3. For bulk changes, choose **Add group** or **Remove group** for the category. **Share one set** spreads additions across the active group and disables group removal. **One set per member** repeats additions and allows removal across the whole active group. Review the listed quantities and owners before confirming.
4. **Units per stackable item** accepts 1–99, subject to space and stack limits. **Equipment rank** uses 0 for all ranks and 1–11 for native ranks 0–10. It filters additions and removals. Existing gear retains its rank. The Toolkit respects cypher limits and has no overflow stash.
5. **Advanced catalog** exposes additional records. Choose one recipient for eligible unbound artifacts. Turn on **Artifacts** within the catalog for artifact groups. Only the exact artifact copy added by the Toolkit can be removed this way, while its ownership can still be verified in this area.

For player-specific armor and cloaks, choose the Last Castoff’s character name and slot as the recipient. Character restrictions still apply. Locked companion equipment remains protected. An empty group means there are no eligible items for that recipient and filter. A single review covers up to 512 changes. Check the skipped count before confirming.

### Loot recovery

**Collect encounter loot** starts off. Enable it before combat to track fresh, visible drops from defeated hostiles. Choose **Loot recipient** for new drops in this area. Pending items keep their original recipient.

**Require approval** starts on. Review pending details, then choose **Approve collection** or **Leave at source** before departing. Changing the setting cannot approve existing requests. Opening the bag, reloading or leaving the area can invalidate a request. Excess stays at the source. The Toolkit cannot retrieve an item after a script removes the bag or takes you away. Collect important drops manually whenever possible.

Shins, equipment and supplies are selected by default. Cyphers start off. A radius of 0 permits any visible eligible drop. Minimum value and rank start at 0. With approval disabled, collection can run at Crisis end, before a cinematic or before area exit. The optional interval runs outside combat, with 0 disabling the timer.

**Bonded artifacts** have a separate group. Select the Last Castoff in **Item catalog**, enable **Advanced catalog**, then **Artifacts**. Eligible copies start unequipped in the bag at their native rank. Equipping one can trigger game effects. Removal requires the tracked copy in the same bag before a trade, area change or reload. Scripted and character-locked items can remain unavailable.

### Merchants

Enter `stock:` or `sold:` and add a name or item ID if desired. Use `#2 stock:` for the second page. Pages contain up to 48 rows. Clear the query to start over. Check the price and perform trades in the native shop.

Check **Recent sales** and current visible stock, then use the game’s shop for buyback. History covers the current area and can expire after a restock or reload. **Remove newly sold goods** starts off. Turning it on can permanently prevent buyback for eligible new sales. Leave **Keep unique items** on to protect supported artifacts. These merchant and loot preferences persist in Toolkit settings and travel with gameplay profiles.

### Equipment

Type a new name such as `Travel 1` in **Search**, refresh and choose **Save set** for the correct character. Names may use up to 32 letters, digits, spaces, underscores or hyphens. Use a different name to keep another set. The local `Outfits` folder beside `ProjectTsunami.settings` stores each `.outfit` separately from profiles.

Enter the saved name again in the same campaign and choose **Equip set** for its owner. The Toolkit uses owned gear and existing weapon sets. It can reorder quick items only when the same links can be identified unambiguously. **Hide cloak** changes appearance until the area changes or you reload.

### Recovery

If a review expires, refresh and verify the selected character and inventory again. If a batch or transfer fails, stop and reload your separate save before retrying. Check persistent preferences separately after a reload. Turn off loot collection and sale cleanup to return to manual collection and normal shop behavior.

## Exploration, combat and display

Open the Toolkit in a loaded game. Close other windows and let the party stop. Select a setting, review the proposed value, then confirm. A switch uses **1** for on and **0** for off. Ordinary percentage controls start at **100**. Most edits require safe exploration and a game that allows saving. Trial of Iron, transitions, conversations and cutscenes block edits.

**Saved preferences** apply across characters in the same Toolkit configuration. Restore the defaults below on the same page. **Area settings** expire when you load a save, change areas or leave the game. Closing the Toolkit leaves them in effect. Resetting a rule affects future events. A completed purchase, a spent ability or an awarded resource stays changed. Keep a separate save before experimenting.

### Exploration

| Control | Default and use | Duration |
| --- | --- | --- |
| Direct walking | **0** off, **1** WASD, **2** IJKL. Hold Ctrl + left Alt and press a direction. Diagonals work. | Saved |
| Walk from map | Off. Open the local map and hold Ctrl + left Alt while right-clicking visible, walkable ground. | Saved |
| Follow selected walkers | Off. Follows the first selected walker during a Toolkit order if the camera is free. | Saved |
| Travel pace | **0** native, **1** walk cap, **2** run. With either override enabled, Ctrl + left Alt + G switches between them. | Area |
| Walking speed, Running speed, Speed while imperceptible | **100%** each, range 50–175%. An adjusted imperceptible rate replaces the ordinary rate only while the native effect is active. | Area |
| Pan smoothing, Zoom smoothing | **0** off, up to 150 ms each. Start with 40 ms. Set each to zero to clear its remaining motion. | Saved |

Select the walkers before moving. Keep the Toolkit closed, use keyboard and mouse mode and unpause. The game checks every selected destination and path before an order. A blocked route, overlapping destinations, ambiguous floor or changed selection can cancel the order. Try fewer walkers or a nearer point. A valid map click can close the map even if the final path check fails. These controls issue walking orders. They cannot teleport or trigger world travel.

Release the keys to stop requesting steps. The current step can finish. Clicking, pressing Escape or losing focus stops repeated orders. Release Ctrl and Alt before trying again. Manual panning, zooming, changing the selection or another camera owner can interrupt follow. Keep the pointer away from the scrolling edges. After an ordinary walk finishes, a lingering run setting can carry over. The Toolkit checks the active movement command before applying your selected pace again. An explicit walk or run order, a joystick task, a combat action or an ambiguous movement command keeps the game’s own speed. For a full speed reset, use pace **0** and all three speed rates **100%**.

Ctrl + Alt with **W A S D I J K L G M** is reserved in Toolkit shortcuts. An exact game binding takes priority and can block an entire walking layout. Choose the other layout or leave direct walking off. Exploration shortcuts accept either Ctrl with **left Alt**. Release Shift, right Alt, AltGr and Windows keys. Other software may still reserve a shortcut. The Toolkit leaves game bindings intact.

Camera smoothing applies to manual input while the game permits control. Pausing, dialogue, another camera owner and Crisis framing can suspend it. The gait readout reports sample count, first, median, 95th percentile and maximum in milliseconds. It measures the next qualifying movement update after a toggle. Frame samples show the corresponding frame intervals.

### Combat rules

These options apply in the current area. **Reset Crisis modifiers** returns them to their defaults and cancels pending recovery. You may adjust combat rules during an active Crisis when the game allows it.

- **Block enemy attack damage**, **Hide party from hostile targeting** and **Skip new cooldowns** start off. Protection takes precedence over incoming damage scaling. Environmental hazards, scripted damage and Effort costs remain possible. Targeting filters can leave area effects and scripted actions intact. Skipping an eligible new round or Crisis cooldown leaves charges, use limits, item rules and rest requirements intact.
- **Incoming damage** and **Outgoing damage** start at **100%** and accept 25–300%. They apply to recognized hostile attacks between active party members and enemies. **New party summons in rounds** starts at **100%** and accepts 50–200%. Existing durations stay unchanged.
- Party and enemy **attack roll** controls start at **5**. Enter 0–10 for a modifier of −5 to +5. **Critical range** starts at **3**. Enter 0–6 for −3 to +3. These apply to eligible single-target attacks against defenses. The game still resolves the roll.
- **Recover lost Health** and **Recover spent pools** each start at **0%**. Choose up to 100% before combat. Recovery runs once after the Crisis, up to each survivor’s starting value. It requires the same party member, pool and maximum, plus a clear exit within 30 seconds. Lowering the rate during combat limits recovery. Injuries, charges and items stay unchanged.
- **Dispel a hostile summon** is a single confirmed action during your turn. It appears as an action only for an eligible temporary summon in an ordinary encounter. Native removal may take time. Story encounters and protected actors are excluded.

### World tools

All settings here expire with the area. The location and elapsed days are informational. Sleep may advance the story.

- **Mark current position** starts clear. Set **1** to mark the Castoff’s position. Ctrl + left Alt + M attempts a checked walk back. Set **0** to clear before marking another spot.
- **Show map terrain without discovery** starts off. It hides the local map’s fog overlay while the map is open. Native visibility and travel checks remain. The separate reveal action can change saved discovery.
- **Pause near visible trap triggers** and **Reject toolkit paths through traps** start off. The first can pause once per nearby visible generic trigger. The second checks Toolkit routes. Neither option finds every trap or disarms it.
- **Rest allocation points** starts at **100%** and accepts 50–200%. Applies to eligible recovery allocations up to missing pool points. Sleep costs and scripted rewards remain native.
- **Merchant sale proceeds** and **Merchant purchase cost** start at **100%** and accept 50–200% independently. Close the shop before changing them. Review the fresh quote before confirming. **Scripted shin awards** starts at **100%** and accepts 50–300%. The separate wallet editor requests an exact balance. XP has its own control.

### Camera and display

**Game interface scale** is saved. Choose **4** to restore the native interface. Presets **1–7** correspond to 85, 90, 95, 100, 105, 110 and 115%. **0** selects automatic sizing. It uses 105% below 1360 pixels wide or 800 high, 110% on other screens at least 2000 pixels high, and 100% otherwise. Unsupported dimensions fall back to 100%. Scaling applies to the recognized game interface. An external scale change can take priority. Toolkit window size and reading size have separate settings.

**In-game reading size** starts at **100%**. Choose up to **135%** for supported conversation rows, journal entries and tooltips. This saved setting scales the size chosen by the game. It preserves the native font and line spacing. Some labels still use the standard size. For long conversations, set the size before speaking. An active animation, partial scroll, another window or a history over 256 entries can block a live adjustment. Close the conversation and try again.

### Achievements and privacy

Achievement search reads available localized names and descriptions. Hidden locked entries are omitted. A missing catalog or unknown state can mean the game has no active storefront connection. This page leaves eligibility rules intact and offers no award or reset action.

**Block Unity CrashLog exception reports** is a saved preference, off by default. Turning it on filters future exceptions at the supported legacy Unity callback while the Toolkit is active. Turning it off restores the normal callback. If the filter is unavailable, exceptions may still be reported. A detected component alone cannot confirm transmission. This setting leaves other services and reports already in flight untouched.

## Story, training and effects

Keep a separate save before editing a character or trying a dialogue rule. Make changes during quiet exploration. The controls can be read-only during a conversation, Crisis, save, load, open game window or Trial of Iron.

Choose a row, enter the offered value and select **Review change**. Check the target, effect and cost before choosing **Confirm change** or **Cancel**. Complete checkpoint verification first if enabled. Search again if a review expires.

### Story

These options start off. Enable them before a conversation. At a reply prompt, open the Toolkit and select **Story**. Reopen the page after each reply.

- **Show reply requirements** lists displayed replies in game order, recognized conditions and some unlisted direct alternatives. Displayed entries can be disabled. Unlisted alternatives are for inspection only.
- **Spoilers and direct effects** shows recognized immediate Tide changes, shins and simple numeric story variables. The game can apply further effects. Reading a preview never selects a reply.
- **Dialogue skill checks** uses ordinary rules at **0**. At **1**, a character one rank short can qualify. At **2**, an eligible minimum can pass regardless of rank. The inspector marks adjusted requirements. Only isolated positive minimums on direct, unscripted player replies outside a Crisis qualify. Payments, items, class, speaker, quest, Effort and Tide requirements keep their original rules.

Return the skill setting to **0** or load a save to clear the override. Returning to the menu clears both display options. Restore an earlier save to undo an actual story decision.

### Allow both Wayward quests

This option starts **off**. It lets either a male or a female Last Castoff pursue **Wayward Son** and **Wayward Daughter** in the same playthrough.

1. Make a separate manual save in Sagus Cliffs before speaking to Mother Temaz. Keep it until both quests are complete.
2. During quiet exploration, close other game windows and open **Story → Allow both Wayward quests**. Set the value to **1**, choose **Review change**, then **Confirm change**. The game must allow saving.
3. Speak to Mother Temaz. On your first visit, the usual opening leads to the original quest. The added topic names the other child. Choose either lead, confirm its journal entry and return to Temaz to report the outcome. Speak to her again for the other lead.

**Peaceful route with spoilers**

After each turn-in, save to a new slot and check the journal.

- In **Wayward Son**, ask Piquo about his past, speak to Crooked Qeek in the Underbelly, and tell Piquo she misses him. Persuade him that they can support each other. Avoid resting or advancing the murders while Qeek is at risk. Visit the Underbelly to check that they are together.
- In **Wayward Daughter**, help Loss-of-Self remember her family. First, learn her name from Iyene in Government Square. The Falling Star secret can pay for the information if you still have it. Return to Loss-of-Self and share what you learned.

**Ashen Imitation** can change this route. For the sequence above, help Loss-of-Self and report to Temaz before shutting down the Probability Engines in the Buried Crossroads. The original shutdown and follow-up conversations still apply. This preference does not shut down the Engines, prevent deaths or force a particular ending.

Both positive slides can appear in the same extended ending. The game decides which slides you earn. Accepting both quests leaves the choices, skill checks, rewards and consequences in your hands. The Toolkit preserves the Last Castoff’s gender and uses the conversations in your own installation.

The preference applies to **all characters using this settings file**. Set it to **0** to stop offering additional quests. Keep the Toolkit installed to finish an accepted quest. Removing it restores the original gender restrictions. Reloading a save leaves the preference as you set it. To undo a story decision, restore your earlier save and check the setting separately.

If a topic is missing, check the setting and journal, finish any special greeting and speak to Mother Temaz again. Check that she and the relevant child are available and that the quest has not already ended. Later story events, including shutting down the machine connected to Loss-of-Self, can close an opportunity. Restore a save from before the conflict. The Toolkit cannot revive anyone or reset a failed quest.

### Training plans and ability rules

**Training plans** displays role, progression, gender and available portrait references. If a full party fills the list, search for the character’s name. To transfer supported paid choices between compatible playthroughs, follow these steps.

1. Choose **Export to slot** and a free number from **1** to **8**. This appears when supported paid choices and an empty slot are available.
2. To transfer between installations, close the game. Copy the plan to a free slot under the other loader’s configuration directory. Use `Training/Plan-1.training` through `Training/Plan-8.training`. Back up existing plans.
3. Open **Training plans** for the same role, class, descriptor and focus. Confirm each currently legal purchase separately. Conflicting choices, missing abilities or incompatible formats can prevent use.

Plans contain no XP, gear, portraits or story history. Removing a plan file leaves completed purchases in place.

**Ability rules** lists native progression options. The standard class progressions offer rank improvements at eligible mid-tier steps. Choose **Open advancement** and confirm 1 to leave the Toolkit. If a tutorial appears, dismiss it and press **Advance** on the character sheet. Choose and confirm the advancement in the game. The Toolkit cannot remove a learned ability or refund the cost. Eligible new abilities follow **Skip new cooldowns** while it is enabled. After loading a save, check the rule again. It starts off. A listed ability can be read-only. Check the XP cost before confirming a paid step. Use an earlier save to reverse a purchase.

### Effects

Compare live pools, Edge and Effort with base values, bonuses and observed sources. Caps or conditional rules can leave an unexplained difference. The game’s current values take precedence.

Star eligible effects to keep up to 16 favorites locally. Set **Favorites only** to **0** for the full list.

Some visible, non-stacking, self-created temporary stat bonuses allow a one-unit duration adjustment within 1–20 native rest or Crisis units. Copies require a recipient who lacks that bonus and passes the game’s checks. Use **Remove this copy only** before expiry or loading. Only one exact copy is tracked at a time. Loading can clear that handle while the effect continues. Restore an earlier save if needed.

### Performance

Measurement starts off. Enable it, close the Toolkit during the exchange, then reopen **Performance**. Switching measurement off keeps readings until you resume measurement or return to the menu.

**Reply to ready frame** includes normal pacing. A conversation ending before the next ready canvas can drop a sample. **Dialogue frame times** tracks consecutive active frames with the Toolkit closed. Each series uses up to 256 samples for the median, 95th percentile, maximum and count at or above 100 ms.

**Party history** shows the current roster. While measurement is on, it also records observed XP and departures. A dismissed character can disappear from the scene after you reload. The reserve list can be empty even when the game retains that character’s progress. After a companion returns, let the game finish updating and refresh the Toolkit before checking stats. A companion can recover at the end of a Crisis. A death event alone cannot establish the cause of a failed quest. Reload a pre-loss save for recovery.

## If something looks wrong

| What you see | What to do |
| --- | --- |
| **Inspection only** or a locked row | Close game windows, allow movement or dialogue to finish and search again. Check the required game mode and character. |
| **Review expired** | The target or context changed. Search again and review the fresh proposal. |
| **The native state did not advance** | The game reported no change. Check the prerequisites or current stock. |
| **The result could not be verified** | **Stop. Do not repeat the action or overwrite the checkpoint.** Reload the separate save. A change may already have occurred. |
| Settings cannot be loaded or saved | Check **Diagnostics**. Keep a copy of the existing settings before attempting recovery. Resolve the error before importing or exporting profiles. |
| Text is crowded or a control is off-screen | Use **Settings → Reset interface**, then increase **Panel text** or **In-game reading size** one step at a time. |

For setup, removal and loader-specific details, see `INSTALL.md` and `COMPATIBILITY.md`.


## Keeping an expanded party together

At a supported doorway, the game chooses its normal entrance and formation. When a character in slots 5–8 would land on someone already placed, Project Tsunami looks for a nearby walkable position with room around it and a path to the leader. It keeps the original landing if the checks fail. It leaves the first four positions alone.

This only runs for an eligible linked transition with an expanded party. Loading a save preserves recorded positions. Cutscenes, combat, forced moves, scripted arrivals and other unsupported cases can still leave characters close together. If characters overlap, select the party and issue an ordinary movement order on clear ground. If a member cannot follow, reload your separate checkpoint and try a different approach. Keep that checkpoint until you have checked everyone.

The Toolkit’s experimental travel option has separate rules. It only offers a short move on the same map after checking the destination and route for every party member. First visit the landmark in normal play. The game must record a new visit, either through its visit flag or its discovery reward system. Markers the game marks as visited by default, moving targets and unsafe routes remain unavailable. A visible point of interest can remain read-only. It cannot take the party between maps or rescue a character from an isolated floor.

## Reloading near a conversation

A rapid reload near a conversation trigger produced an error during testing. The save still loaded. Let nearby conversations finish before reloading. The cause remains under review.
