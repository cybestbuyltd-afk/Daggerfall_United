# NPC Minds, NPC Voices and the Journal - every feature

This file lists every feature of NPC Minds, NPC Voices and the Journal in Daggerfall United, one feature per bullet.

Keep this file up to date: every new feature adds one bullet here in the same change.

## NPC Minds

### Setup and controls

- NPC Minds is built into the game and is on by default.
- The start screen has a "Built-in add-ons" list where NPC Minds has its own page.
- The "Enable NPC Minds" line on that page turns the whole system on or off.
- You copy your own AI key and paste it from the clipboard in the settings window.
- The paste tick box unticks itself after the key is saved.
- A screen message confirms the pasted key without showing it in full.
- The key stays on your computer and is sent only to the AI service you chose.
- Press G while you face a person to talk to them.
- Clicking a person and picking the SPEAK FREELY tab also starts free talk.
- Press Enter or click OKAY to say your line.
- The list of regional places (Where am I, the nearest city, hamlet, village, inn, homestead or landmark) is the topic "Where is - Places nearby..." in the talk; the R key no longer opens it, so R is only a letter you type.
- Press Escape to end the talk.
- Press F10 in the game to open the NPC Minds settings window.
- The F10 window opens by itself once per session when AI is on and no key is set.
- The top line of the F10 window tells you what to do next.
- The F10 window stops opening by itself once a key is pasted or AI replies are turned off.
- The talk key, the journal key and the settings key can each be changed.
- A key name that is typed wrong in the settings is ignored.
- The start screen page, the F10 window and ESC > Mod settings always show the same values.
- Setting changes apply at once without a restart.
- A one-time hint tells each new character which key opens the journal, the story book and the help.

### AI service and model

- You can choose OpenRouter, OpenAI or a custom server address as the AI service.
- A custom address works with LM Studio, Ollama or any OpenAI-compatible server.
- Any model name your service offers can be used, and the default is openai/gpt-4o-mini.
- The model list offers recommended models, all models of your service loaded online, or a name you type.
- With the OpenAI service the list shows only the OpenAI models.
- Changing the service sets the model back to the default of that service.
- A newly chosen model is used from the next reply.
- The F10 window has a "Test connection" button.
- The game shows a clear message for a wrong key, no credits, an unknown model or a rate limit.
- Without a key the game still works with offline replies, trade, town life, the journal and a plain story book.
- When the AI model refuses to answer, the request is tried again.
- An AI answer that repeats a field is still read correctly.

### Talking

- Free talk happens inside the normal talk window of the game.
- You type in the top box and the answer appears in the talk log.
- The person stops walking and turns to face you while you talk.
- A TONE choice lets you speak Polite, Normal or Blunt.
- You can switch to TELL ME ABOUT and WHERE IS in the same talk.
- If you leave before the answer comes, the answer is shown on the screen.
- The reply length can be short, medium or long.
- People stay in character as medieval folk of the game world and never speak as an AI.
- One-click lines ask common things, such as "About yourself", "Any work for me", "Heard any rumors", "What do people say" and "What's the news".
- One-click actions do common things: Show me your goods, Share a meal, Tend my wounds, Travel with me and Give or sell an item.
- A "Bio & memories" button opens the page about the person.
- A Skills button in the talk lists every skill that person has learned, the level, and how they came by it.
- Mind, on the talk screen and in the classic topic list, opens a character dossier: their portrait, name and trade, an overview, mood, purse and opinion, trait bars in two columns with a mark where each trait started, feelings, body, experience with every learned skill, and notes taken only from what they really remember, written whole; each list scrolls in its own box, and the wheel elsewhere turns to their life and ties, their skills, and then the rest of the record.
- The dossier's "Life and ties" page writes out the person's age, town, home, workplace, post or guild and whereabouts, what they are doing now and why, spouse, family and ties to others, the cause of each strong feeling and whom they are jealous of, their bond with you, times met, promises and the trouble they want help with, health, food at home, tools, and their life story, all from the saved record.
- Both loading screens show the bar in the game's retro frame: a brass-edged panel with a LOADING plaque, the changing line in serif letters, and a gauge that fills in blocks.
- An "AI settings" button opens the settings from the talk window.
- A "How to talk (help)" page in the talk window explains free talk.
- The new talk screen keeps the person in clear view and wears the New Classic look of the game's own windows (slate panels in brass frames, serif lettering, the set's buttons and pictures): corner cards for mood, relationship, place and time, one framed box with the name plate on its edge, what they said and the replies, and a bottom bar with Trade, the town journal, Topics, the typing line and Goodbye. The typing line stays open while they are thinking; Enter sends that line when the reply arrives, the same as a spoken line. Each person is given a character from their own traits and trade, saved and shifted by what they live through; a newborn starts between the parents and coming of age writes it again.
- The chosen reply on the new talk screen lies on a wine-red bar with an arrow and is picked with the pointer, or with Up, Down and Enter.
- While the new talk screen is in use the old stone window is never drawn, not even for a moment when a talk starts.
- On a monitor the new talk screen turns your view onto the person and tips it down so their head and shoulders stand above the dialogue box, and gives your view back when the talk ends.
- The classic stone talk window is the one used until you choose otherwise, on the start screen under Built-in add-ons, New Classic UI, Talk window, or in game with F10, Talk window.
- Topics on the new talk screen holds everything the classic window offers, read from the game as it is now: Tell me about, Where is a place, a person or a thing with their groups such as banks, stores, guilds, temples, taverns and regional, Work, and the polite, normal or blunt tone.
- The new talk screen has three buttons, Polite, Normal and Blunt, under the place card for the tone you speak in; the one in use is lit and it counts from your next line.
- A topic picked there is answered by the game's own facts, directions and map marks, and the person says them in their own words.
- Topics also lists the NPC Minds questions, including giving, selling or showing an item from your pack.
- With each answer the person's AI offers four short lines you might say next, each about what was just said, shown as the replies on the new talk screen.
- A child's answer loses only the sentences that state a life the records do not give them, and the rest of what they said stays.
- A person's goods with prices, the question before buying, the skill page, the bio and the talk help open inside the box of the new talk screen, not in a separate old window.
- The classic talk window shows the person's trade, mood and relationship to you under their portrait.
- F10, Talk window, switches between that screen and the classic stone window.
- Replies use real names, places and times.
- Typing mistakes in your line are read kindly.
- People use your name once you have told it.
- While the person thinks about a plan, the screen shows "(Name thinks it through...)".

### Greetings and normal topics

- People who met you before never call you a stranger and never deny knowing you. A first meeting is only that; a few meetings make an acquaintance; many meetings mean they know you.
- During a conversation the regional-places key lists real towns, inns and landmarks in this region and gives a bearing; it does not replace what the person says.
- Asking "tell me about yourself" always gets a real answer.
- Empty or evasive lines from the AI are rewritten before you read them.
- A person who is hostile can be asked a second time.
- The lines of a hostile person notice your purse and whether your weapon is drawn.
- Every greeting comes from the opinion the person has of you.
- Talking about who was to bring or give something, or denying that you promised it, is not read as you handing it over, so nobody answers "your hands are empty" to it.
- Whether you are handing something over is decided by how the person's own mind read your line, and only what is really in your pack ever changes hands.
- When somebody says they will bring, fetch, make or pay something for you later, that is written down as their own promise, and they are reminded it is their task and not yours.
- A person's own promise to you is kept only when the thing really reaches you or their plan for it ends well, and it then makes them more reliable in the eyes of the town.
- A person who meets you again and still has not done what they promised has broken their word: they remember it, learn from it, become less reliable, own it when it comes up, and promise more carefully afterwards.
- A promise nobody came back for, or whose plan you called off, simply lapses and nobody is blamed.
- The journal shows whether a settled promise was kept, broken or lapsed.
- Somebody who promised to bring you a plant or herbs goes and gathers it the next day, keeps it ready for you, and hands it over when you come for it.
- A thing that was promised to you is handed over as owed, even by somebody who would not give you a gift.
- A reward you were promised appears on a trade list, marked in gold letters, and you take it yourself only after the task really happened; saying you did it does not finish the task or pay you.
- Clicking a townsperson who is out in a fighter's body talks to that person, and names them, instead of saying you see a warrior.
- A person asked what they have learned, how they have changed or what they are good at answers from their real record of skills, lessons, dropped habits and promises kept and broken.
- The talk page of a person shows how their nature has moved since you first met them.
- A person who said they handed you something the game had to stop takes it back in their own words in their next line.
- A sentence about a death, a theft, a creature, a trip, treasure, a trouble or a place the record does not back is removed, and is not said again.
- A person the game already draws inside a tavern, shop or house is not given a second walking body there.
- A person who twice claimed to hand over what they did not have learns to say so only with the thing in hand.
- A person told they got something wrong checks their promises and memories, owns the mistake or calmly states the record, and never blames you for it.
- A dispute about who said or promised what does not lower what a person thinks of you.
- A promise that was kept is treated as finished and is not offered or handed over a second time.
- A person remembers how they opened their last four talks with you and does not begin the next one with the same story, news or words.
- Quest people keep the greeting of the game so quest text is never lost.
- The random "rejected" greeting of the game no longer blocks a talk.
- People refuse to help only when their opinion of you is below -40 or you threatened them.
- The answers to TELL ME ABOUT and WHERE IS are spoken by the AI using the facts of the game.
- With "AI speaks the normal topic answers too" off, normal topics give the original game answers.

### What people know about you and the world

- People see your armour.
- People see a drawn weapon.
- People see your wounds.
- People notice wet clothes.
- People react to a werewolf or wereboar form.
- People know your guild ranks.
- Sharp-eyed people may spot the curse of a vampire.
- People know your real record of quests done, quests failed and foes slain.
- People know the date, the time, the season and the holidays.
- People know the weather only as they can perceive it: seen in the street, heard as rain or storm indoors, and otherwise they say they would have to look outside.
- Indoors, people know what kind of building they stand in and whether it is their own home, their workplace or neither.
- Indoors, people know the furniture and things that really stand in sight of the two of you, taken from the game's own layout of that building.
- People who live or work in a building also know what stands in its other rooms; a visitor does not.
- People name only things the game's own object list has a name for; a thing without a name is left out, never guessed.
- People tell apart who is in the room with you and who is elsewhere in the building.
- Indoors, people know where the real door to the street is: how many steps, on which side of you, on which floor and whether it is in sight.
- Asked for the way out, a person points to that real door.
- In the street, people know the nearest buildings whose doors are in sight, by their real names.
- People keep apart what they see now, what they remember, what they heard and what they do not know.
- A person indoors does not describe what happens in the street or the market right now as if they watched it.
- Asked to describe the place, a person glad to help names several real things, a person on their guard asks why you want to know, and a person at work answers in a few words and turns back to it.
- People know your crimes and your kills.
- People know the quests in your journal.
- People know what happens in their town.
- People know the news of the region.
- People know who is away from town.
- People know which dungeons are dangerous.
- People see the scene around you: who attacks you, from where, how hurt you are, a kill you just made, your allies, the crowd and day or night.
- Each piece of knowledge has a source: seen by the person, known by the whole town, or only a rumour.
- People say which of the three sources their knowledge has.
- Every person knows the public places of their town.
- People do not give away who lives in a private house unless they have a reason to know.
- People say where a relative is only from what they know the relative is doing.
- People know the nearest real dungeons, graveyards and towns by name, kind, direction and distance.

### Personality and memory

- Every person has a lasting bio.
- Every person has a personality.
- Every person has a life goal.
- Every person has ten numeric character traits that real events slowly change.
- Every grown person has a trust of their own, starting from who they are and moved by what really happens to them.
- What you really do to a person is kept on their own record: a gift, help, a kept word, a fight beside them, a deal, a broken word, a lie, blackmail, a crime they saw, a threat or an insult.
- The game decides what a grown person does with your words from their traits, their regard and those deeds: help, answer plainly, answer briefly, ask why, refuse, change the subject, disagree, sidestep, hear you out, or end the talk.
- A harmless question is never met with "why do you ask", and only someone with a real grudge turns it away.
- One talk lasts a limited number of exchanges, from their patience and how they stand toward you, and the game ends it when that runs out.
- A worry about home, food, money, health or kin is raised only when the records hold it, and a sorrow only with the cause recorded for that sadness.
- The death of a relative is a sorrow for the kin who remain and changes how they take a harmless question, and a neighbour who was nothing to the dead is not given it.
- Every person has values, fears and aims.
- A weekly aim can turn into a plan the person makes alone.
- Every person forms a view of themselves from their own deeds.
- A person without a family to keep starts from a view of themselves that comes from their own strongest trait or their trade.
- A person sees themselves as provider for a house or protector of kin only when the records give them a spouse, a child or kin.
- A person values a household or kin only when the records give them one.
- A person with no spouse, child or kin on record never says they work for, feed or protect a family or household.
- A life story, goal or secret never names a family the records do not hold, also when the AI writes it.
- A person does not announce how they see themselves unless asked what kind of person they are.
- Every person has an opinion of you from -100 to 100.
- Every person has a mood.
- People remember every conversation with you.
- People remember what you did.
- After a real talk the AI writes a summary of your whole history with that person.
- People know how many times they met you and how long ago the last time was.
- People have relations to each other: friend, rival, sweetheart, enemy, family, debtor and spouse.
- Ties between two people can be different in each direction.
- Family ties and marriage ties are never forgotten.
- Promises between you and a person are tracked.
- Debts between you and a person are tracked.
- A kept promise builds trust.
- A promise broken by one day is brought up by the person.
- People make vows of their own, keep them, or break them when they are overdue.
- Memories are stored with their day, place, source and how sure the person is.
- Old memories fade each week into short summaries.
- Dates like "yesterday" inside memories are corrected as days pass.
- The "Bio & memories" screen shows the bio, job, purse, goods, spouse, shop, beliefs, opinion, relations and recent memories.
- The same screen shows habits and lessons of the person.
- The same screen shows the skills of the person.
- The same screen shows what the person is doing now and why.
- The same screen shows hunger, rest, food, gold and practice.
- The same screen shows a loan and the last lesson learned.
- The same screen shows the town purse, food, price, tax, watch, council, works and feasts.
- The same screen shows the last two records of the event ledger.
- The same screen shows a "Today" timeline with the hour of each thing the person did.
- People get titles from the record of their town.
- A stranger with the same name as a person you know is treated as a new person.
- Newcomers get unique generated names.

### Feelings

- Every person has joy, anger, fear, sadness and jealousy, each from 0 to 100.
- Each feeling keeps the reason it has.
- Real events raise and lower the feelings.
- Feelings fade a little each day.
- Sadness that lasts three days or more becomes depression.
- Family, spouse and friends mourn a person who died.
- A person who is angry or jealous enough may slap you for small damage.
- A person in deep depression has a crisis that is never fatal and never shown.
- Visiting a depressed person and talking kindly helps them.
- How you treat a person reaches their spouse, family, sweetheart and friends.

### Persuade, threaten and bribe

- You can persuade a person with your words.
- Persuading uses Etiquette with nobles, priests, scholars and guild people.
- Persuading uses Streetwise with everyone else.
- Your Personality and the opinion of the person also count when you persuade.
- You can intimidate a person.
- Intimidating uses your Strength, level and Streetwise against how tough the person is.
- You can bribe a person.
- A bribe is judged by your Streetwise and its size against the purse of the person.
- Greedy people take bribes and honest people are offended by them.
- You pay a bribe only when it is accepted.
- The result of each try is shown on the screen.
- Each try trains the skill you used.
- After three failed tries with one person in a day, that person will not be swayed until tomorrow.

### Talking to monsters

- You can talk to creatures that can speak, such as orcs, giants, harpies, daedra, centaurs and human bandits.
- You start the talk with G while your weapon is sheathed.
- You can ask a creature for safe passage.
- You can tell a creature to leave, which is easier when your level is higher.
- You can offer gold, at a price of 25 gold per level of the creature.
- You can ask a creature what lurks nearby.
- Your skill in the language of the creature decides the result.
- Streetwise or Etiquette decides the result with human foes.
- A failed talk makes the creature attack.
- Each creature can be bargained with twice.
- The replies of a creature notice your weapon, your gold and the place.
- Offering gold with an empty purse does not use up one of the two tries.
- Quest monsters never agree to leave.

### Trade, gifts and services

- People trade real items with you.
- A friend charges you less and a person who dislikes you charges you more.
- The gold you pay goes into the purse of the person.
- You can buy by words, for example by saying you want to buy a candle and then handing over the real price.
- You can bargain over the price.
- You can sell items to a shopkeeper by talking.
- You can give an item from your pack as a gift.
- You can ask for a gift back.
- Nothing changes hands by words alone, so an item or coin moves only when the game really moves it.
- Sharing a meal restores your fatigue and some health.
- Priests, herbalists and alchemists can heal you.
- Healing is free for close friends.
- A close friend who is a healer tends you in person.
- A healer who promises a potion really gives it, at most one a day.
- Herbs you bring for a remedy end up in the remedy.
- A job to bring herbs is paid and then closed.
- People who like you can give you gold up to a limit you set.
- Close friends can give you goods.
- People craft a real item when you bring the ingredients, such as a tonic, a charm or a sword.
- A crafted item is yours when it was promised to you and otherwise joins the goods of the maker.
- Temples heal the hurt for a fee.
- Mages enchant goods.
- A paid mage-gate can send a person to a neighbouring town in a day.
- You can order a crafted item from a craftsperson.
- You can invest in a person with a share of 50 gold or more.
- An investment of 150 gold or more opens a stall.
- An investment grows each week, more with a skilled owner who has a shop and less in a famine.
- You collect your share by talking to the owner.
- An investment can go bust.
- An investment is lost when the owner dies.

### Romance and family

- You can flirt with people.
- "GO NOW" makes the person come with you in person and follow you through doors.
- "MEET LATER" sets a meeting with a map mark and a note in your notebook.
- The person waits at the meeting place from one hour before to three hours after the set time.
- Standing someone up hurts their opinion of you.
- A person goes out with you when their opinion is -10 or higher.
- A person invites you to their home when their opinion is 15 or higher.
- A person can become your sweetheart and later your partner.
- You can have one partner at a time, and a wife or husband counts as that partner.
- The house of your partner becomes yours: unlocked, shown on the map and saved.
- When your partner lives in a house the town built, that house becomes yours and not the old house it was modelled on.
- The shared house keeps the name of its household on the map.
- The shared house stays yours when you marry your partner.
- When your partner moves house, the house you share moves with them.
- The shared house goes back when you are no longer together or your partner dies.
- Selling the shared house behind the back of your partner, wife or husband ends it.
- Sleeping in the house of your partner leaves you fully rested and healed once a day.
- Walking home with someone and meeting someone at home lead to the house they really live in.
- You can marry a partner whose opinion is 75 or more after three or more days together.
- For a wedding you both walk to the temple.
- Bandits may rarely kidnap your partner to a dungeon.
- You free a kidnapped partner by beating every captor.
- After ten days the town council may vote to pay a ransom of 150 gold for a kidnapped partner.
- After three weeks a brave captive may escape on their own.
- A sweetheart or partner can also be kidnapped while you are in another town.
- You can break up with a partner.
- The "Romance and going out" setting turns all of this on or off.
- A grown person of a house who has no shop, hall or employer to go to is at home in the day, asleep there at night, and out only on a feast or fair day.
- The council can vote to hold a fair for a real holiday or a market day, and on that day the square is decorated, people gather, and those who have wares sell them.
- When someone is killed in the streets, two townspeople are sent the next day to take the body to the temple.
- Townsfolk court each other and marry.
- A widow or widower mourns and may later love again.
- A partner who hears you court someone else becomes jealous.
- A jealous partner who is with you storms off.
- A jealous partner may confront the rival, attack the rival or fall into sadness.
- The watch jails a partner who attacks a rival.
- With "Deaths and trials" on, a jealous partner may very rarely harm the rival.
- When a person dies the spouse inherits.
- Without a spouse the children share what is left.
- Brothers and sisters may quarrel over what is left.
- A lonely friend may leave gold to you.
- An heir inherits the shop till, the house and the leases.
- A shop owned by a child is run by an adult relative as guardian.
- Children are fed by their parents, and the bread dole is only the last resort.
- Families share meals, talk at home, greet each other and care for each other.
- People in a family have roles in the household.
- People visit family in other towns.

### Life stages and bodies

- Every person has an age that goes up by one every 360 days.
- A person is a baby under 3, a child under 16, grown from 16 and old from 60.
- Married couples have children.
- A newborn is a whole person from the first day, with a name, two parents, a home and needs of their own.
- A newborn gets their own child picture on the day they are born and keeps it for all of childhood.
- A child's picture is one of Daggerfall's own pictures of a child, a boy's for a boy and a girl's for a girl.
- A baby lies in the cradle and is never shown, because the game has no picture of a baby and none is made up.
- Parents know their baby is in the cradle and say so when you ask.
- From the age of 3 a child stands at home with the family.
- From late morning to mid afternoon children play in the street by their own door.
- The children of a house the town built play by the door of that house, and not by the house its plan was copied from.
- A child whose built home does not stand yet stays indoors until it does.
- A baby's day says the cradle at every hour and never says play.
- Up to six children at play are shown near you at a time.
- The children the game itself placed in the houses of a town are townspeople from your first visit, before you speak to any of them.
- Such a child has the name and the picture the game gave them, and is the child of the adults in that same house, or of a couple in the town when that building has no adult.
- The children the game itself placed in houses, taverns and temples leave the building for the same play hours.
- In the evening the children are indoors again.
- You can talk to a child like to anyone else, and the talk window shows the child's own name.
- A child's talk menu is only free speech: no work, no goods, no meal, no healing, no journey and no gift.
- A child answers as a child of their age, in a sentence or two, and a stranger gets one short line before the child goes back to playing.
- A child asked about mother or father says the names on the record, and a child with no parent on record does not invent one, a stall or a life alone.
- Parents and children know how old the children are and speak of it.
- Children are never tried, exiled, hurt or killed.
- At 16 a child comes of age.
- A child who comes of age takes a trade that follows from their lessons and their parents.
- A child who comes of age gets a purse of their own, a vote, and the right to court, marry and move out.
- The town journal records the day a child came of age, and the person remembers it.
- On the day they come of age a person gets one grown body and keeps it for the rest of their life.
- A grown child who still lives with their parents is shown at home in their grown body.
- This holds in a house of the game's own and in a house the town built.
- The children the game placed in houses grow up too, and their child picture is put away for good that day.
- A story child of the game, such as a quest person, stays a child.
- From 60 a person is old and frail, so a sickness or wound starts one grade worse.
- From 70 any birthday can be a person's last, and the chance grows with every year.
- A grave sickness or wound that nobody treats can kill when it gets worse.
- The old die of an untreated grave sickness more often than the young.
- A sickness or wound that is treated never kills.
- The plague can kill.
- Children, story people, the keepers of the game's shops, guilds and temples, and people bound to you never die of age or sickness.
- No one dies of age or sickness when "Ordinary residents can die" is off.
- Every such death records its real cause and the age of the person.
- The town hears of a death as news, and the kin are told and remember it.
- After every such death there is mourning, a funeral, the reading of the will and the passing on of posts.
- A person's look is saved once and is never replaced.
- A person the game draws as a standing picture is that same picture at home, on a visit and on the road.
- A person the game placed in a building has the picture the game draws them with even before you have ever seen them.
- A walking person who is in view never turns into somebody else after a load.
- A person met in the street keeps the clothes and the face they were first seen with.
- Putting a person away and showing them again shows the same look.
- A child is never drawn as a grown person, and a grown person is never drawn as a child.
- A townsperson who fights beside you or against you is drawn as themselves and not as the game's armed fighter.
- A fighter who is under an invisibility spell is not seen, like any other fighter.
- The only time a body changes in a whole life is the day a child comes of age.

### Companions and fights beside you

- A person who trusts you fights beside you for two days when you ask "Travel with me".
- The kind of fighter fits the job of the person.
- A companion keeps their own look while they fight beside you.
- A person is always the same kind of fighter, of their own gender.
- Companions follow you.
- Companions catch up after doors and dungeons.
- Companions come back after you load a game.
- Companions share your kills, which gives them skill, gold and a better opinion of you.
- A companion who falls is carried home wounded and is never killed.
- Companions have morale.
- Kills raise morale.
- Being hurt, being outnumbered or seeing you near death lowers morale.
- A shaken companion says so.
- A companion whose morale breaks runs home ashamed.
- An inspired companion shrugs off wounds.
- You can dismiss a companion in the F10 window.
- Up to three people with a body can stay with you at once.
- Brave townsfolk fight beside you when you are attacked in town.
- Timid townsfolk run for the watch, who then come and fight.
- Townsfolk who help you in a fight are never killed and are carried home wounded.
- A friend who is struck down while helping stays hurt for some days.
- The "Companions travel and fight beside you" setting turns companions on or off.

### Plans

- A second AI request turns what you agreed in a talk into a real plan with steps.
- Saying you will do it, and being told to come back with what you find, writes that task at the place they named: it shows on the HUD and under J, Plans, as soon as they say it.
- The planner reads your typing mistakes kindly.
- Plans use only real places and real people.
- Saying only "Follow me" makes the person walk with you without a plan.
- A plan step can be to follow you.
- A plan step can be to rally up to three allies.
- A plan step can be to fetch the guards.
- A plan step can be to go to a place.
- A plan step can be a fight, where thieves, rogues, orcs or cultists really appear.
- A plan step can be to talk to someone.
- A plan step can be to spread word in town.
- A plan step can be a real quest.
- A plan step can be an errand the person does alone.
- On an errand the person can bring other people to you.
- An errand that cannot reach its person fails with the true reason, such as dead, jailed or gone.
- A plan step can be to meet at a place and an hour.
- A meeting can be set at any named building of the town.
- A plan step can be to accuse someone before the watch.
- After an accusation the watch looks into it: proof means jail, little proof means a fine, and no proof means nothing happens and the town hears of it.
- A plan step can be to tell someone something.
- A plan step can be to give something.
- A plan step can be to report back.
- A plan step can be to fetch a person.
- A plan step can be to persuade a person.
- A plan step can be to bring an item.
- A plan step can be a deed of the person, such as buying a house, burning a barn, stealing a ledger or mending a roof.
- A deed in a plan is really carried out and its result is judged by the game.
- Crimes in a plan wait for the dark.
- Deeds have real effects: gold, wounds, flight, jail, grudges, a new owner, a shop or town talk.
- Your legal standing drops when a crime you took part in is found out.
- A plan step can be to warn the watch.
- A person who warns the watch leaves, finds a patrol in about half an hour and tells them the real matter.
- Two members of the watch join a fight that lies ahead after such a warning.
- After a warning the watch makes extra rounds for two days.
- When a place in a plan does not exist, the plan uses the tavern and tells you so.
- People who hold a post may leave it for a day for a plan.
- Quest people, nobles and children send help instead of coming along.
- You can have several plans at once.
- A plan can wait for another plan, shown as "Once X is back".
- A box asks you which plan goes first when two plans clash.
- A waiting plan starts when the other plan is gone.
- A waiting plan is called off after seven days.
- The current plan is tracked at the top left of the screen with its time, such as a meeting hour and how long until then.
- With the New Classic screen the tracked plans are a task list with a header that counts them and a button that folds the list away, each task its own entry between thin lines, and arrows or the wheel to move a list longer than the panel once F12 has freed the pointer.
- Messages from the people and the town are shown whole in the New Classic message panel, which stays above the quick slots and can be folded away, or is a thin one-message line at the top of the screen if the settings say so.
- A guide marker on the map shows where the plan goes next.
- A window at the end of a plan shows what it changed: goal reached or closer, opinions, standing, news, pay and the next wish.
- The end of a plan is written in your notebook and in the story book.
- Gathering the people is never counted as the end of a plan.
- Friends bring plans of their own to you, such as clearing a dangerous place, getting even, an errand, a prayer or a day out.
- People remember whether a plan worked or failed.
- A plan ends with the reason when its person dies, is jailed or is exiled.
- Saying "let us call off the plan" or choosing "Give up" ends a plan as called off.
- A plan that is called off counts as cancelled, not failed, and is remembered.
- A plan ends with an honest line: "Carried out: ..." or "Did not happen: ...".
- Saying "New plan: ..." replaces the plan you had with that person.
- When a person agrees to only part of what you asked, only that part is planned.
- People walk off to do their part when you say goodbye.
- Friends who were rallied go home after the plan.
- A refusal never becomes a task.
- A deed a person promises that gives you no work starts without asking you for a yes.
- Nobody agrees to visit a person they know is dead.
- A person knows about the task or meeting they have with you when you talk to them again.
- The "Plans and living stories" setting turns plans and stories on or off.

### Living stories

- A plan with a fight or a quest can grow into a living story.
- An AI director writes the next chapter from what really happened.
- Each chapter has a title, the person who gives the next task, up to two side missions and town news.
- A story has up to eight chapters and then an ending.
- Without AI a short story is told, with a ringleader and then the end.
- A story never gets stuck, because the next chapter is asked for again when it fails to come.
- When the giver of a story dies, another person brings the next task.

### Quests and jobs

- The problems of people become requests to you, in a talk or on the street.
- Requests are real quests with a journal entry, a marker, a foe and gold.
- When you solve a quest the person tells everyone.
- A failed quest is remembered.
- A person gives up waiting for you after 20 days.
- Jobs come from the goals of people and from town events, such as clearing a house, a dungeon bounty or getting an item back.
- An offer of work does not also say there is nothing for you. A refusal names no task.
- You can hold at most two jobs from townsfolk at a time.
- Extra job offers go into your notes.
- The reward comes from the purse of the giver first and then from the town purse.
- You are told who paid the reward.
- The reward waits when nobody has the coin.
- Neighbours take up the pleas of other people and finish them.
- A neighbour can clear rats or spiders for someone.
- A neighbour with the right skill can deal with a beast far away.
- A helper is thanked in gold and both people remember it.
- A helper who fails hands the plea back.
- A plea names its real cause.
- Only one person can claim a plea.
- A plea is cancelled when its cause ends.
- A healer in a plague town asks you for a cure as a real quest.
- The "NPCs give jobs (real quests)" setting turns jobs on or off.
- The "Rumours" setting lets people tell you rumours that are saved in your notebook.
- A guild officer knows their post from the game's own data: which one service they give, which guild they serve and who the other officers in the hall are.
- A guild officer knows whether you are a member, your rank, and whether you qualify to join.
- Ask a guild's quest giver for work in talk and the game's own quest offer opens over the talk, to accept or refuse.
- A guild's quest giver never makes up a task of their own; the only work they give is the guild's real contract.
- Ask an officer to join their guild in talk and the game's own joining opens, with no test or errand, and his words do not send you to someone else.
- Someone in a building is told who else is standing there and what service each one gives, and does not send you to a house for a person who is in the room.
- Anyone you talk to knows which guilds you have joined. A member of that guild also knows your rank, your reputation and how many of its tasks you have finished.
- When a trainer, smith or other officer opens their service, their words do not say they cannot do it.
- Ask a trainer, a guild smith or another officer for their service in talk and the game's own page for it opens.
- A quest giver knows the real task you carry from them, including the foe, the place and the time, in the words the game used when they gave it.
- Report back on a task in talk and the quest itself settles it, as a click on the giver does.
- A person who has a part in one of your running quests knows which quest it is.
- A banker, a repair smith, an innkeeper and a witch can open the bank, the repair bench, room renting and the coven's task or summoning from talk.
- A named great person, such as a king or a queen, is told who they are and what court they belong to.
- The name plate in talk shows an officer's post instead of a made-up trade.

### Enemies who come back

- A gang leader who escaped or was spared comes back later with more henchmen.
- The family of a loved one you killed hunts you.
- You can choose to spare a leader who yields.
- You can keep the loot of a band or give it back.
- The loot is the real coin of the band, and it goes to you or to the town purse.
- Only foes who can speak beg for mercy, carry a purse or become a lasting enemy.
- Mercy is offered only by living foes who yield at one fifth of their health or less.
- Foes made by NPC Minds are scaled to your level.
- At most five foes made by NPC Minds are alive at one time.
- A person who is hated in a town meets bounty hunters.

### Finding people and places

- Asking where a person is marks their home, workplace, waiting spot or tavern.
- A person who works in a shop or hall the town built is marked at that building and not at the old building it was modelled on.
- A person who lives in a house the town built is marked at that house and not at the old house it was modelled on.
- A plan that sends you to talk to a person or to go to their house leads to the house they really live in.
- A job giver who waits at home waits in the house they really live in.
- A person who is walking gets a marker that follows them.
- The game says so when the person is already inside the building you are in.
- A person who is away, jailed or dead is named as such instead of being marked.
- Several markers can be shown at once.
- People give real directions and mark the place on your map.
- A place is marked on your map only when you ask for it, for example with "mark it on my map".
- A gold marker on the screen floats over the door you look for.
- An arrow at the top of the screen points to the marker when it is out of view.
- The marker shows the distance.
- The marker is removed when you arrive.
- A dungeon, graveyard or town a person tells you about is marked on the travel map with a journal note.
- People tell you leads about real places as a fact, a rumour or a legend, and when you ask where that treasure or sighting is they name the same place again.
- A dungeon lead you follow really has the loot or the creatures that were told of.
- Towns have no guard tower, so the watch is found on patrol.

### Daily life and routines

- People eat, sleep and work by the clock.
- People work in the day, visit the tavern in the evening, go to the temple at times and are home at night.
- A person you know may be found drinking in the tavern.
- Each person has a state that says what they are doing and where.
- Only people whose state puts them inside a building are found inside it.
- Each worker has a workplace, which is a shop or hall or an outdoor place such as fields, woods, the coast, the streets, the road or a mine.
- Up to four people you know within 60 metres walk real street routes to work, the tavern, the temple, home or the square.
- A person who is away from town is not seen on the street.
- When a known person leaves town, their walker turns into an unknown passer-by while you are not looking.
- Guards keep a day watch and a night watch.
- On each named holiday every townsperson takes a part that suits their trade and nature (tavern, market, temple, alms, contests, tales, home), paying real coin, giving real alms, practising at the contests, remembering it, and the town records the day.
- The news a town sends down the road is also written into the Bay's history book, and once a day a townsperson who meets travellers hears a piece of the wider world's news or an old tale, remembers it as hearsay, and the town notes that word came.
- At work each person goes through the steps of their trade (forge, anvil, bar, table, shelves), and when you are in the room you see them walk from one work place to the next, tavern guests included; a crafter who is truly skilled now and then finishes a masterwork that the town records and sends out as news.
- The members of a guild, order or temple in town hold what their faction really does every few days (a weapon drill, a scholarly debate, alms for the poor), which is real practice or real coin for them, a memory, a town record and news; a secret faction's doings stay with its members.
- When the province goes to war the town hears of it, people grow afraid, the guards and fighters drill every few days, and everyone can tell you who the war is with and that no army has come here; no soldiers are placed in the streets.
- The Emperor's other agent travels the Bay on the map, and when the road brings them to this town an innkeeper gives them a room, is paid from the agent's own purse and remembers the guest, and the town records the coming and the going.
- The town's adventurers, mercenaries and guild fighters band together as a named company, take a contract from the guild job board, really leave for the place, and are paid by the guild when most come home unhurt; the company keeps its record of contracts kept and lost and takes on new people when it loses some.
- At night someone tempted breaks into a sleeping neighbour's house or shop for coin and goods, the guards of the night watch may catch them at the door and bring them to court, the goods are sold next day to a dishonest trader who asks nothing, and rarely someone pays a hard person to kill an enemy in the night.
- The town's labourers and people out of work carry for pay, the poorest first: a shopkeeper pays a porter for the day, someone pays a courier to take word to a friend who is glad of it, and a priest sends a runner with a meal from his own larder to someone hurt or ill.
- Goals of people move forward each day.
- People make friends, become rivals, fight and steal.
- Every town you know lives each day, also while you are away.
- A town you come back to catches up on the days you missed in batches, with no day skipped.
- A jump of a month is handled without breaking the town.
- A town day runs the same way each time from the same state.
- Deeds of townsfolk also happen while you rest or travel.
- People act without AI when you are not near: they look for food, share food, tend family, ask for advice and keep watch.
- Many choices use ties and character, such as whom to hire, whom to make heir and which healer to visit.
- Lessons change later choices, for example a robbed trader hires a guard and a scared person stays close to home.
- People who are warned of a danger stay home or become careful.
- People who feel in danger skip the tavern and the feast, and the most careful leave outdoor work.
- Guards, tavern staff and priests keep their posts in danger.
- After a killing in the street wary people stay home.
- People who were lost for a long time can come home again, and the town notes it.
- The "Towns live on while you are away" setting turns life between visits on or off.
- The "Society simulation" setting turns jobs, shops, marriages, adventures and the town journal on or off.

### Needs, health and care

- People get hungry and must eat.
- People get thirsty and drink at home, at the well or at a stream.
- A damaged well makes it harder to drink.
- People sleep at home, at the inn or in the open.
- Sleeping in the open gives only half the rest.
- A room at the inn costs 2 gold a night.
- People can be injured or fall ill.
- A hurt or ill person can have a carer.
- Treatment helps a hurt or ill person get better.
- An untreated injury or illness can get worse.
- An injury or illness can leave a lasting effect.
- Illness spreads to people who share a place or a family.
- An ill person stays in bed.
- A brawl can leave real injuries.
- A sick person picks the better healer unless they trust another one more.
- Family tends a hurt or ill relative.
- A person with the skill to tend the sick gets a relative up a day sooner.

### Skills and learning

- Every person has a skill book with named skills.
- Skill levels are beginner, novice, capable, skilled, expert and master.
- Work is practice for the skill it uses.
- A higher skill gives more goods or coin from the same work, and a master makes about a third more.
- Doing a deed for the first time begins a new skill.
- Reaching a new rank is remembered by the person.
- The town notes a newly skilled hand.
- A person has at most eight skills.
- A skill that is not used gets rusty, down to half.
- Every person has an urge to learn that rises each day.
- Curiosity, ambition, idle time and an unmet need raise the urge to learn.
- When the urge is full the person does one learning act.
- A learning act can be to try something they were told about.
- A learning act can be to learn what a need calls for, such as a kitchen garden, foraging, tending the sick or self-defence.
- A learning act can be to ask someone to teach them.
- A teacher may refuse, and the pupil keeps the wish to learn.
- A learning act can be to practise.
- A learning act can be to read what the town has written down.
- A learning act can be to write down their own know-how for others.
- A learning act can be to explore.
- Side skills are used in spare time, such as growing meals in a garden, gathering herbs or mending a tool.
- People can invent their own techniques.
- People can blend two skills into a new one.
- The AI may name a new skill, but each skill is bound to a fixed field: grow, gather, craft, build, trade, heal, fight, speak, teach, lore or explore.
- A person has at most three ideas of their own, with 15 days between ideas.
- The effect of an invented technique stays between 5 percent worse and 25 percent better.
- The AI names at most two new skills a day, and only in the town you are in.
- People think over their work once a week.
- A skill a person was only told about stays "told" until they try it.
- Talking with others counts as practice for a person.
- People pass tips to each other in conversation.
- A person who practises talking is believed more.
- You can teach a person a skill by explaining it.
- A few words teach nothing.
- An impossible skill is refused.
- A street fight is practice in fighting.
- People who are bullied learn self-defence and drill it.
- A person with fighting skill can fight off robbers.
- An apprentice learns the way of the master.
- A master binds an apprentice, teaches them and lets them graduate.
- An apprentice can inherit the shop of the master.
- People who build learn the building skill.
- Way-finding and fighting skill help on expeditions.
- A person remembers when a skill made the difference on an expedition.
- Skilled people are drawn to the wilds.
- A practised speaker can carry a divided council vote, and the journal says whose words carried it.
- Your own motions and votes on the council are never swayed by a speaker.
- Selling is a skill that raises the takings of a stall.
- A skilled seller gives way less when a buyer bargains.
- Selling over the counter is practice, up to a limit each day.
- Parents teach their children at home.
- A pupil never passes the teacher through lessons alone.
- Teaching is practice for the teacher.
- Temple and guild people also give lessons.
- A guild hall holds a class every third day.
- A class teacher needs a skill level of 40 or more, and teachers take turns.
- A class has up to five pupils.
- The town pays the teacher 3 gold and 1 more for each pupil.
- With an empty town purse only a generous teacher still teaches.
- A class is written in the town journal.
- People speak of the last class they went to.
- Learners without a class raise the wish for a guild hall.
- You cannot sit in a class.
- Asking "who is the best smith here?" gives a true list of up to eight skilled people.
- You can ask a person to teach you once a day.
- A person teaches only skills of their own at level 25 or more.
- A trade lesson raises your Mercantile skill.
- A healing lesson raises your Medical skill.
- A speaking lesson raises your Etiquette or Streetwise skill.
- A fighting lesson raises a weapon skill or Critical Strike.
- An exploring lesson raises Stealth or Climbing.
- Lessons in other fields are shown without a gain for you.
- Guilds give tasks and craft drills to members.
- Craft books written by guild members are read later by others.

### Habits and own deeds

- Every errand or plan a person carries out is remembered as a habit.
- A habit stores what was done, the steps, how it went, the feeling and the lesson.
- A known habit starts at once, with the line "(Name knows how to do this...)".
- A habit is matched to the real places of the town the person is in.
- A similar habit is shown to the planner as an example.
- A person never repeats a deed that failed twice.
- A deed that failed more than it worked rests for five days.
- About every 30 game minutes the most troubled person in town acts on their own.
- An own deed comes from a habit or from an AI idea.
- AI ideas for own deeds are limited to one request per game hour and one deed per person per day.
- A message "In town: ..." tells you about an own deed.
- A deed that works calms the person and a deed that fails makes things worse.
- A habit that worked is shared with the town.
- A habit is reused at once only when every word of the goal fits.
- A shared habit is not reused when its words name the person who did it first.
- An own deed pays at most 15 gold.

### Work and economy

- Each person has a job.
- Shops and temples have staff with matching jobs.
- Shops have a till, pay wages and let the owner draw coin.
- A business has opening hours.
- Staff enter their workplace only when it is open.
- People look for hire, change trade or open a stall.
- Work earns a wage, skill and goods.
- Savers open a shop.
- A household has a savings target, a meal reserve and weekly rent.
- People own things with a purpose: personal, household, business, gift or for resale.
- Items are really used: food is eaten, medicine is taken, tools are worked with, gifts are given and stock is sold.
- Tools wear out, cost 8 gold to buy and can be mended.
- Food spoils, with a limit on how much a home and the market can keep.
- Prices of goods move with stock and demand.
- The price of a meal moves between 5 and 12 gold.
- The price of food rises when food is short.
- Food sellers charge double in a famine.
- Farmers sell their food to the market.
- About one town person in four grows food when the town takes up land.
- Goods move along a chain from grower to maker to seller.
- The land has pools of farmland, fish, timber, stone, ore and herbs.
- The pools fill up again with the seasons.
- Fishers trade their catch.
- Wages of town workers come from the town purse.
- There is a lowest wage.
- Honest work is always paid.
- The town buys food from outside when its stock is low.
- The town sells wares to other places for 2 gold each.
- A bread dole feeds people who have nothing.
- People make contracts for delivery, purchase, rent and escort.
- A contract has parties, a deadline, payment, part payment, breach, refund and a record of who is reliable.
- People lend each other coin.
- A loan can be repaid, missed or defaulted, and a default can start a quarrel.
- Everyday news is real: a loan moves gold, an illness puts someone in bed and a robbery takes real coin.
- The town taxes its people.
- Game shops, quest rewards, the bank and your own gold stay outside the town economy and are recorded as transfers across its border.
- You can donate gold to the town purse.
- You can pay for a shop to hire a worker.
- Heroes get up to a quarter off and villains pay up to a quarter more for the goods of townsfolk.

### Travel and trade between towns

- People leave for real towns, the nearest first, and arrive there as themselves.
- Traders make trade trips with a day of return.
- Trade trips deliver real goods, and a shortage in the other town eases.
- Food merchants who visit sell a little under the local price and then go home.
- Travellers can be robbed on the road.
- Traders learn which routes and towns pay.
- Traders trust towns that treated them well and avoid towns where they were robbed.
- A trader can hire a guard for 12 gold, which cuts the risk of robbery to a third.
- Up to two more traders can join a trader as a caravan, which lowers the risk further.
- News from other towns arrives only after the time the road takes.
- A warning in the news of the region is heeded after the same delay.
- People move to another town for safety, coin, a free home or family.
- Refugees leave a town in trouble.
- A newcomer finds a room and takes up the trade the town called for.
- Newcomers are invited by the town or drawn by its wealth.
- Neighbouring towns have a standing with each other.
- Towns send food aid to a neighbour.
- Towns make trade pacts.
- Towns can have a dispute.
- Trade wagons warm the tie between two towns.
- A claim that most of a town believes travels to other towns.

### Homes and buildings

- A house holds at most four people.
- People without a home use the inn or sleep rough.
- People can lease a room.
- A room costs 8 gold a week, and the rent really goes from the tenant to the landlord on the rent day.
- A tenant who misses the rent twice is put out and remembers it.
- A lease ends by itself when the tenant or the landlord has died or left town, or when the tenant lives somewhere else.
- Somebody who already rents a room is not offered a second one and is not taken as a landlord.
- People under one roof know who is the landlord and who rents from them.
- You can rent a room.
- Your rented room costs 8 gold a week, taken from your purse on the rent day and noted in your journal.
- After two unpaid weeks your rented room is no longer yours, and your journal says so.
- Only owners, their household and tenants enter a home.
- An empty home is locked.
- Hovering over a home shows its owner.
- Breaking into a home is a crime.
- Ambitious people save, borrow and ask the council for leave to build.
- A new house or shop rises on a plot at the edge of town.
- You can walk into a new building when it is finished.
- The family of the owner lives in the new house.
- Until a finished house stands in the world, its owner's family goes on living where it lives.
- A husband or wife who joins the owner of a house that does not stand yet joins them under their present roof.
- On the day a finished house stands, the owner and the kin living with them move in together and remember it.
- Each built house or hall has its own inside with its own rooms.
- A house has a living room, a bedroom and a kitchen.
- A shop has a counter and a store room.
- A hall has a meeting room and an office.
- Built buildings still stand after you load a game.
- Built buildings are shown on the town map with a coloured footprint and a name.
- Each built house has a unique name such as "X's house".
- The game's house, shop or guild whose plan a built building copied keeps its own door, name and people.
- Each family is at home only in its own house, never in the house that shares its plan.
- Two families that share one copied plan are two households, and only the people under that roof are named as living there.
- A walk up to a built house uses the nearest door, the same door the map mark uses.
- A house that is still being built is not yet anyone's home.
- Waking beside a partner happens in that town of that region, not in another town of the same name.
- A house door asks about breaking in only when a household is recorded there, everyone who lives there is out, and nobody is visiting; a house the town simulation does not claim keeps the people already inside it.
- The person you are talking to is still in the room after you close the talk, and stays until you leave the building.
- A built house belongs to the family it was built for and is never handed out as an empty house.
- Beds are counted house by house, so a built house and the house its plan came from do not fill each other.
- Somebody wrongly recorded in another family's built house moves to kin, to a free house or onto the street, and remembers it.
- A relative of the family, a tenant or the owner recorded on the door of a built house stays as one of the household.
- A finished council house that stands empty with no owner is given to the latest comer without a house, and the town hears of it.
- A house of the game's own is called after the household that lives in it now, on the map, on the door and inside.
- Somebody who moves in with people already living there takes their house name and does not rename the house.
- A house whose named owner died or moved away is called after the grown person who has lived in it longest.
- An heir who lives in the house they inherit makes it their house by name the same day.
- A house nobody lives in any more gets the game's own name back.
- The label on a door names only living people of that town, never the dead or a person of another town.
- A name you wrote on a building yourself and your failed lockpick record are kept when a house is renamed.
- A house of the game's own is never shown under the name of a house the town built.
- Seized or abandoned houses are sold or let.
- A vacant house is let by the town itself to somebody without a house, who lives there as the town's tenant.
- The rent of a house the town lets goes into the town's purse.
- Nobody is moved out of their own home to be the landlord of a vacant house.
- A town's tenant who does not pay is put out, and the house stands vacant again to be sold or let.
- A family that is away from town still holds its house.
- No new children are born in a town when every home is full.
- A home that burns down is rebuilt.
- Staff keep their jobs when a shop gets a new owner.
- Essential roles in town are filled again when the holder is gone.
- A market stall is a business without a building.

### Council and town building

- A town with five or more adults has a council.
- The council votes on building permits.
- The council votes on taxes.
- The council votes on extra watch.
- The council votes on feasts and festivals.
- The council votes on ransoms.
- Councillors vote by their nature and their ties.
- A tax rise needs a reason.
- The council sits from 7 to 18 and works in phases.
- The council saves for works by setting aside a tenth of the purse each day.
- The council gives up saving for a work when no progress is made for a long time or the purse stays empty.
- Public works are voted, paid from the town purse and built by real builders.
- Several builders can work on one work, and the purse tops up the cost.
- A build that was refused can be asked for again.
- The town can build town houses with room for six more people.
- The town can build a lamplit road that makes trips safer and brings more merchants.
- The town can build a granary that keeps up to 300 spare meals.
- The town can build a watch house after two killings in the street, which lowers fear and makes the streets safer.
- The town can build a town market.
- The town can lay out farmland.
- The town can raise a statue of a hero.
- The town can build a town hall.
- The town can build a cistern that restores the well.
- The town can build a guild hall.
- The town can build a fountain.
- The town plans roads by need, as paving, gravel or a dirt track, with a cost and stages.
- Road works can be cancelled and taken up again.
- The well, the bridge, the road and the gate decay over time.
- Repairs use timber, stone and coin.
- The town hall can be entered and has a reception clerk while it is open.
- Notices hang in the town hall.
- Citizens bring petitions to the town hall.
- A petition has a goal, a need, the coin raised and the givers.
- An approved petition creates real work.
- You can support a petition or a fund drive.
- Free towns, vassal towns and seat towns have different council powers.
- A seat town cannot raise taxes alone.
- A vassal town cannot vote a ransom or raise a guild hall.
- The town records daily numbers about its state.
- The limits of the simulation can be changed in its configuration.

### Elections and your seat on the council

- Elections are held every year, and the first one comes three days after the town economy starts.
- Voters prefer honest people with a proven record over rich people.
- Candidates stand with a platform.
- The town checks its trust in the council in the middle of a term.
- Citizens can petition for an early election.
- Corrupt councillors take coin for themselves, which can bring an early election.
- Officials can be honest, biased or corrupt.
- You can stand for election, and so can townsfolk.
- A child cannot stand for election.
- The town reminds people that an election is near.
- When you are elected you can attend, propose, vote and review.
- Your absence from the council is recorded.
- The council goes on without you.
- A proposal of yours that passes starts real work, such as a dirt path that becomes a real road work.
- Your council record holds only what you really did, with no made-up conduct or votes.
- You abstain from every vote you do not cast yourself.

### Guilds, temples, customs and gatherings

- Guilds, temples, the council and shops are institutions with members.
- Institutions collect dues.
- Institutions choose a new head when the old one is gone.
- Towns keep customs of their own, such as Watch-night and the Harvest Blessing.
- A real defence of the town is written into its history with the names of the defenders.
- The town holds a yearly feast on the day of a defence, paid from the town purse.
- A defence is remembered only when it really happened.
- Weddings are held with hosts and guests.
- Funerals are held with hosts and guests.
- People gather for games.
- A councillor or a healer can settle a dispute between two people.
- The town thanks a hero with gold.

### Crime and justice

- People steal, rob and fight for real, with real coin and wounds.
- Only people who really saw a crime remember it.
- A witness can confront you.
- You can pay a witness hush money, up to a limit.
- A witness can report you to the watch.
- You are told why the watch comes for you, on the screen, in the town journal and in the story book.
- Each crime brings only one penalty.
- A reported crime leads to a charge, a hearing and a fine, jail or a clearing.
- A verdict can be appealed.
- The watch has patrols, paid rounds and recruits.
- A town with no coin can have an unpaid volunteer watch.
- When you kill a townsperson the watch comes, the town hears of it and the family never forgives you.
- Only fights, thefts and jealous scenes in the town you are in play out in front of you.

### Insults, threats and fair fights

- A rude remark is answered in the same breath: they show they heard it, and their opinion of you drops.
- A person you insult or threaten acts as fits them: they call the watch, bring a defender, fight back or rally a mob.
- A mob can drive you out of town for some days.
- A threat ends the talk.
- After a threat brave people fight and the others flee and hide until the next day.
- After a threat nobody in town talks to you for about half a day.
- After two vile insults a person walks away for about three hours.
- A warning is not counted as a threat.
- Asking someone to join a fight against others is not counted as a threat.
- A person in a fair fight yields when badly hurt.
- A person in a fair fight stops when you are beaten.
- The same person comes back after the fight.
- The "Insulted NPCs call the watch, bring a defender, fight back or rally a mob" setting turns this on or off.

### Protected people

- Quest people are protected from the simulation.
- The cast of the main quest is protected.
- Named individuals of the game are protected.
- Shopkeepers and tavern keepers are protected.
- Staff of temples, guilds, palaces and services are protected.
- Children are protected until the day they come of age.
- Guards are protected.
- A protected person is never hidden, jailed, exiled, hurt, killed or put on trial.
- A protected person never becomes a companion and never fights you.
- The game never makes up an outcome of the main quest.

### Town talk, gossip and reputation

- You can tell people big news.
- Each listener believes, doubts or is unsure.
- The people of the town discuss your claim.
- Believers act on the claim: they stock food, warn family, hide valuables or tell the watch.
- People who scoff laugh the claim off.
- The town holds a second round of talk the next day.
- Everyone in town knows the claim, how the town is split and their own view.
- You can argue with a person about their view.
- A town holds up to five claims at a time.
- A claim fades after ten days.
- The opinion people have of you spreads by gossip.
- Each town has a standing for you, from hated to beloved.
- Your standing fades by one point a day.
- You can ask "What do people say of me?".
- Your standing is shared with the faction reputation of the game.
- You can ask people to spread the word, and up to three strangers come to you over a week.

### Secrets, beliefs and trials

- Every person has a secret.
- Close friends and family know the secret.
- A trusted friend may tell you the secret of someone else.
- A secret you learn goes into your notebook.
- A person is nervous around you when you know their secret.
- You can blackmail a person with their secret.
- A person you blackmail too often goes to the guards.
- You can spread a secret, which shames the person and turns their family against you.
- People hold beliefs about others, each with a certainty.
- Beliefs spread from neighbour to neighbour.
- Each belief keeps its source and its day.
- Evidence corrects a belief, and the correction spreads to friends.
- Enough believers bring a witch trial.
- A trial ends with the accused acquitted, exiled or burned.
- Burning happens only with "Deaths and trials" on.
- The accused may beg you for help.
- You can talk people into or out of a belief, slowly.

### Mysteries and crises

- An unsolved theft or murder becomes a case with three suspects.
- Witnesses remember the gender, race, trade or smell of the culprit.
- Someone may lie to protect the culprit.
- You ask about a case in your own words to find clues.
- You accuse one of the suspects when you are sure.
- A right accusation brings jail for the culprit, a reward and a good name.
- A wrong accusation jails an innocent person and makes their family hate you.
- A case goes cold after 20 days.
- A plague makes people in town sick.
- A fire burns down a home.
- Neighbours fight a fire together, and a working well helps.
- A famine makes food short.
- You can talk to people about a crisis and they know what is going on.
- The AI brings a town event about every four days.
- A town event can be a beast, a lost heirloom or rats, each of which becomes a quest.
- A town event can be a plague, a fire or a famine.
- A town event can be newcomers, a caravan, found gold, a quarrel or a rumour.
- The same town event is not repeated too soon.

### Bandits, dangers and expeditions

- Bandits are a named band with members, loot and a camp.
- A band stays near a town until it is driven off.
- A band can be broken by an attack on its camp, by a patrol or by hired guild fighters.
- A band moves on after about a month.
- A road can be blocked by a danger.
- Townsfolk go on adventures to real dungeons and are absent from town meanwhile.
- An expedition packs meals.
- An expedition can take a friend along, which raises the chance of success.
- An expedition goes to a real dungeon with a real level of danger.
- Loot from an expedition is checked before it counts.
- An expedition reports back to the town.
- An investigation runs in fixed steps: report, ask, travel, find evidence, discover, decide and return.

### Rival, letters and visitors

- After your third finished quest a rival sellsword swears to outdo you.
- The rival sometimes wants the same job, and takes it unless you finish within three days.
- The rival claims bounties and travels between towns.
- The rival is found in taverns.
- Your partner, close friends and people who wait for you write letters when you are in another town.
- You get at most one letter in three days.
- A courier hands you the letter.
- Letters are kept in your notebook.
- The AI writes the letter with real town news.
- People come to you on the street for a reason: a friend says hello, someone holds a grudge, someone is curious, a witness speaks up, a partner is jealous, someone needs help or someone has news or a plan.
- Nobody comes to you while your weapon is out, enemies are near or you are indoors.
- At most one person comes to you in two game hours.
- At night only a sweetheart or partner comes to you.
- The "NPCs come to talk to you" setting turns visits on or off.

### Street chatter and talk between townsfolk

- Two passers-by stop, face each other and talk, and their lines show on the screen.
- Chatter is about gossip, news, holidays and your deeds.
- The AI writes chatter at most once in three minutes, and offline lines fill the rest.
- Each chatter line is shown once.
- Only one chatter line is on the screen at a time.
- Townsfolk hold real conversations with a place, a topic and turns.
- You can overhear a public conversation and join it.
- Private talk is held only among family.
- A conversation teaches the listener, who remembers who said it and how sure they are.
- The "Street chatter you overhear" setting turns chatter on or off.

### Truth rules

- Dialogue, memories and reports never state what did not happen in the simulation.
- The AI proposes and the game checks and carries out, so the AI alone changes nothing.
- An event ledger records every real event with a number.
- "Strict truth" is on by default and cuts any person, place, event, creature, treasure or trouble that is not already in the world before you read it. Calling it a rumour does not let a treasure tale through, and it is not written into the town.
- Every AI request holds only real places.
- A made-up place in an AI answer is swapped for a real one.
- A boast about deeds you did not do is caught.
- Gossip stays gossip and is marked "Reported by" its teller.
- After a load, memories that the records contradict are dropped.
- The town history shows only things that really happened.
- Plans cannot invent game rules that do not exist.
- Private memories of a person, such as hidden gold or an unspoken secret, are not shown to you.

### Settings

- "AI replies" turns AI answers on, and off means offline replies only.
- "Custom server URL" is used only with the custom service.
- "How long NPC replies are" sets the reply length.
- "NPCs who like you give gold" turns gold gifts on or off.
- "Max gold per gift" can be 0, 25, 50, 100 or 250.
- "Ordinary residents can die" allows deaths in adventures, deadly fights and witch trials.
- The F10 window has a box to type the key by hand.
- The F10 window has "Reload config files".
- The F10 window has "Show file locations".
- The F10 window has a "Clean Memory" line.
- Turning NPC Minds off gives the normal game, and what you gained stays.
- Memories of people wait until NPC Minds is turned on again.

### Saving and memory cleaning

- The NPC world is stored with each save game.
- A new game starts with empty records on Day 1.
- Days are counted as "Day N" of your journey.
- Empty record files are removed at the start.
- Who is with you is stored in the save.
- Companion bodies are kept out of the save file of the game.
- The event ledger is stored in the save.
- Daily limits are kept with the save.
- "Clean Memory" makes every person forget your current character: conversations, memories, opinions, gossip and town talk.
- Your key and settings stay after a memory clean.
- A backup is kept before a memory clean.
- The Clean Memory box unticks itself after the wipe.
- Old test lines are removed from a save when it loads.

### Cost

- A reply costs one AI request.
- Extra requests are used for normal topics, town talk, summaries, chatter, story chapters and letters.
- Town talk uses at most two requests per claim.
- The story book uses one request per day.
- Free models and a local AI cost nothing.

### Honest limits

- A lamplit road is lamps along the road, not new paving.
- A statue and lamps cannot be entered.
- Roads cannot be laid into the world while the game runs.
- Town life is shown through news, the journal, goods and memories, with no farming animations.
- Only a few known people walk the streets with a body.
- Babies are never shown, because the game has no picture of a baby.
- The game has only one picture of a girl, so all girls born in town share it.
- A person shown as a standing picture glides when they move, because the picture has no walking frames.
- A townsperson who fights shows no striking animation, because their own sprite has none.
- Old people look as they did before, because the game has no aged sprites.
- Skill checks in talk start from English phrases.
- Reputation prices do not apply to the shops of the game.

### Tests

- Test checks run in a sandbox and never change your saves.
- A test window says "This is a test run - saves are not changed.".
- In a debug build Ctrl+Alt+End moves the towns forward one day.
- In a debug build Ctrl+Alt+Shift+End moves the towns forward five days.
- In a debug build Ctrl+Alt+Shift+F12 runs a set of society checks.
- Launch options start unattended test runs for a new game, proofs, skills, a long soak run and the society checks.
- The launch option "-npclife" checks birth, childhood, coming of age, old age, death by sickness and that nobody's look is ever replaced.
- The "-npclife" run saves a picture of the children at play and a picture of townspeople fighting as themselves.
- The "-npclife" run follows the same children into their house and saves a picture of the family at home.
- The "-npclife" run walks up to the door of a child the town itself has and checks that the child stands there at play.
- Adding "-builthouse" to "-npclife" runs the street and house checks on a house the town built.
- The "-npclife" run walks into a house whose plan a built house copied and checks that it is still itself with its own family.
- The "-npclife" run checks that a built house is never handed out, that a stranger put on its door leaves and that a relative stays.
- The "-npclife" run checks that an empty council house is given to someone without a house on the record.
- The "-npclife" run checks that the name on a house follows its household through moving in, leaving, death and inheritance.
- The "-npclife" run checks that a vacant house is let by the town without moving anybody, and that rent is really paid for a town house, a room and your own room.
- The log names everybody whose home changed and what happened on each town's rent day.
- The "-npclife" run checks that the family of a finished house that does not stand yet keeps one real roof and moves in when it stands.
- The "-npclife" run checks that the home a partner shares is the house they live in, built or not, and that it stays shared through a wedding.
- The "-npclife" run checks that a person looked for at home is found, marked and waited for at the house they live in.
- The "-npclife" run checks that a person looked for at work is found and marked at the shop or hall they work in.
- The "-npclife" run checks that two families on one copied plan are two households, that a house still being built is not lived in, that a walk uses the nearest of two doors, and that a night at home is in that region.
- The "-npclife" run checks, inside a house, that the door agrees with who is home and that a person being talked to stays in the room.
- The last line of the "-npclife" result says so when a part could not be run, instead of calling it a pass.
- The launch option "-npctalk" walks into real buildings, asks three people "Describe the area.", "I'm looking for the way out." and what they work for, and reads every AI answer against the room's real things, the real door and the family on record.
- The launch option "-npcnature" asks residents the same questions, hands one of them gold, commits a crime before another's eyes, holds a talk past one person's patience, and checks that a death in the family weighs only on the kin.
- The "-npctalk" run checks for the whole town that nobody without kin on record is given a family self-image, a household value or a family goal.
- Launch options can load a save by number or continue the last save.
- The launch option "-vrmode None" starts the game in flat desktop mode.
- A painted townsperson wears one of twenty-one heads of their outfit, taken from the face they were given, and the portrait in a talk is that same head.
- When a talk has no painted portrait and the replacement face is only the parchment card, a blank, or black, the classic face is shown, including when you talk to the same person again.
- A painted townsperson's walk alternates a step and a feet-together pose, and the person stays the same height when they turn.

## NPC Voices

### Turning on and settings

- NPC Voices is built into the game and is on by default.
- NPC Voices has its own page under "Built-in add-ons" on the start screen.
- The "Enable NPC Voices" line turns the whole system on or off.
- The "Enabled" setting turns spoken voices on or off in the game.
- The text of a line still shows when voices are off.
- The "StreetChatter" setting turns voices for street chatter on or off.
- The "FromSpeaker" setting makes a voice come from where the speaker stands.
- The "Volume" setting goes from 0 to 100 percent of the sound volume of the game, with 90 as default.
- The "Speed" setting goes from 70 to 140 percent, with 100 as default.
- The "Voice" setting picks the voice engine.
- The "Expressiveness" setting goes from 25 to 150, with 50 as default, and is used only by Chatterbox.
- The "AutoDownload" setting lets the game download Piper and its voices once, about 100 MB.
- Changes to the settings apply at once.

### What is spoken

- AI replies of people are spoken aloud.
- Plain answers to normal topics are spoken aloud.
- Greetings are spoken aloud.
- Street chatter is spoken by the walker who says it.
- A chatter line waits until the line before it has finished.
- A long line is spoken sentence by sentence so the first words come fast, and that same reply is not read again from the start when the rest of the text arrives.
- A new line from the person you talk to stops the line that is being spoken.
- Voices keep playing while the game is paused in a window.
- A line is dropped when its speaker is gone.
- A line that waited too long for a slow engine is dropped.
- Lines that wait for an old engine are dropped when you switch engines.
- Nothing is spoken while your microphone is open, and the line is still shown as text.

### Cleaning the text before it is spoken

- Actions written between stars are not spoken.
- Asides in round brackets are not spoken.
- Notes in square brackets are not spoken.
- Markup in angle brackets is not spoken.
- Quote marks and underscores are removed.
- A very long line is cut at the end of a sentence after about 700 letters.
- A line with no letters or digits is not spoken.
- The first spoken piece is at least 70 letters long and later pieces are up to 300 letters long.
- A short last sentence is joined to the piece before it.

### A voice for each person

- The voice a person is given the first time they speak is kept for the rest of that game.
- Several people may share one voice.
- A child's higher pitch and an adult's mood change how the line is said, not which voice is used.
- Men get male voices and women get female voices.
- A person who is neither gets a voice from the whole list.
- Each person has a small pitch shift so two people with one voice sound a little different.
- With "FromSpeaker" on, a voice is heard in 3D from 3 to 30 metres.
- A voice plays in plain stereo when "FromSpeaker" is off or the speaker has no place in the world.

### Voice engines

- Piper, Kokoro and Chatterbox run on your computer and need no internet after the download.
- An adult's voice follows what they feel: anger, fear, sadness or joy changes the pace, the pitch and, on Chatterbox, how much feeling is in the delivery.
- A child is spoken in a higher, lighter voice, and a little faster, on every free engine.
- The Voice setting has an optional OpenRouter choice that uses the NPC Minds key and Google's cheap Gemini Flash Lite voice, with a delivery note for the feeling and for a child's voice.
- That cloud voice speaks the whole reply in order, sentence by sentence while the rest is still being written, and keeps a piece it has already spoken so it is not paid for twice; street talk stays on the free engine unless you turn it on.
- The silence around each spoken cloud piece is cut off, so the sentences of one answer follow each other like speech.
- A cloud voice piece that fails no longer keeps the lines after it silent, and each failed cloud call is written to the log.
- The Cloud Street setting lets the OpenRouter voice also speak the talk you overhear in the street, one line at a time, each line paid for.
- After the cloud voice refuses or fails a line, the free voice speaks for the next minute, and a cloud line that arrives after speech was stopped is not played.
- If the key is missing or the cheap voice does not answer, the free engine speaks instead and the game says so once.
- Piper is the default engine, is light and has 109 British voices.
- Piper uses the copy shipped with the game, or a downloaded copy when that is missing.
- Another Piper voice file placed in the voices folder is used when the usual one is missing.
- A change of speed restarts Piper.
- Kokoro is a more natural engine that runs on the processor and needs about 400 MB.
- Kokoro uses only its best voices, eight female and five male.
- Kokoro gives each person a blend of two voices of the same sex and accent.
- A Kokoro voice has a British or a US accent.
- Chatterbox is an emotional engine that needs about 6 GB.
- Chatterbox uses the graphics card when there is one and the processor when there is not.
- Chatterbox copies the voice of each person from one of 16 reference clips, eight male and eight female.
- The reference clips are made from Piper voices and prepared when the engine loads.
- An engine is downloaded the first time you choose it.
- Piper speaks until the chosen engine is ready.
- Screen messages tell you when a download starts, how big it is, when it is installed and when it failed.
- A failed download is tried again at the next game start.
- When an engine is not installed and downloads are off, a message tells you to turn downloads on.
- Piper takes over when another engine fails to start five times.
- Chatterbox refuses to start when the computer has less than 11 GB of free memory.
- When Chatterbox runs out of memory it is stopped and not started again.
- After Chatterbox stops, the game switches to Kokoro if it is installed, or else to Piper, and says why on the screen.
- The engine runs as one hidden background program that starts with the game.
- The background program ends when the game closes, which frees the graphics card.
- Kokoro and Chatterbox install their own private Python, so none is needed on the computer.
- An install log is kept for the engine downloads.
- A download is saved under a temporary name first, so a broken download is never used.
- Old sound files are cleared.
- The engine and voice shipped with the game stay in the game folder, and downloads stay in the save data folder.
- Other mods can ask NPC Voices to speak a line, to stop, whether it is speaking and whether it is ready.

### Your own voice

- Hold Tab, speak and let go to say a line with your voice.
- Holding the middle mouse button works the same way.
- In VR holding the trigger of the left hand works the same way.
- Pressing the voice key while you face someone opens the talk and starts listening.
- The "VoiceKey" setting changes the key to hold.
- A key that types text is refused as voice key.
- While you hold the key the screen shows "Listening... let go to say it.".
- With the online engine the screen shows the words heard so far.
- After you let go the screen shows "Understanding what you said...".
- Before the line is sent the screen shows "You will say: ..." with your words.
- The "Engine" setting chooses offline or Windows online speech recognition.
- The offline engine is the default and runs on your computer.
- The Windows online engine needs online speech recognition turned on in Windows and an internet connection.
- The "Accuracy" setting chooses a fast model of about 150 MB or an accurate model of about 470 MB.
- The offline model is downloaded on first use, and you are told when it is ready.
- The offline engine and model shipped with the game are used when present.
- The "Microphone" setting picks the first microphone whose name holds the text you type.
- An empty "Microphone" setting uses the default microphone of Windows.
- On a monitor the stock "Headset Microphone" value also means the default microphone of Windows.
- A recording can be up to 30 seconds long and stops by itself.
- A recording shorter than a quarter of a second gives a message.
- A silent recording gives a message that names the microphone and says how to fix it.
- The voice of the person stops when you start to speak.
- Your spoken line starts with a capital letter.
- A shout, a raised voice or a quiet voice is heard from the microphone, and a laugh written in the words is heard too.
- A joke can make the person laugh, sarcasm is answered as mockery, and anger or a shout is answered as that.
- A line you speak while the person still answers waits up to 20 seconds and is then said.
- The chat box takes no typing while the voice key is held.
- Alt+Tab does not start listening.
- A message tells you when nothing was understood.
- A message tells you when the person cannot be spoken to freely.
- A message tells you when the conversation is over.
- A message tells you when no microphone was found.
- A message tells you to choose the offline engine when Windows speech is off or not available.
- The offline engine is told the names to expect, such as the person, the town and the guilds, so they are spelled as in the game.
- After an error nothing is tried again until you release the key and press it again.
- Listening is cancelled when the talk window closes.
- The offline engine understands English only.
- The offline engine uses a quarter of the processor cores, between two and eight.
- Sound notes such as a blank audio mark are dropped from your line.

## The Journal

### Opening and closing

- Press J to open the journal.
- The journal key of the game also opens it, so it replaces the quest journal of the game.
- The notebook key of the game still opens the notebook of the game.
- The journal is drawn as a magic book over a dark backdrop.
- The book opens on the Contents page each time.
- Each chapter keeps the entry you chose and the list page you were on.
- J or the journal key closes the book.
- A brass seal on the book closes it.
- The entries are gathered fresh from the game each time the book opens.
- A source that fails to load is skipped so the rest of the journal still shows.

### The book and its chapters

- The book shows a list on the left page and an entry on the right page.
- Ten ribbons open the parts of the book: Contents, Quests, Plans, Leads, People, City, Events, Days, History and Townsfolk.
- Townsfolk lists everyone the game places in the town you are standing in, in the houses, the street, the guilds, the taverns and the shops, children included, with each real family kept together, and opening a person shows that person's family and work.
- Asking the same thing again is felt: a short-tempered person grows irritated and may end the talk, a patient one answers the same truth again, and neither reads a biography aloud or turns the question into a sale.
- Each ribbon has an icon and a count.
- The ribbon of the open chapter glows and sticks out.
- Each chapter has a full name and a short line that says what it holds.
- In a small window the book shows one page at a time, with a "Back to the list" button.
- Turning a page plays a short animation with a quiet paper sound.
- Any key or click skips the page turn.
- With "JournalAnimations" off pages change at once and the glow does not pulse.

### Contents page

- The Contents page has the title "Adventurer's Journal".
- The Contents page shows "Day N of your journey" and the date.
- A search box looks through titles, people, places and the text of every entry.
- The search also finds entries that are finished.
- Every word you type must be found in an entry for it to match.
- The search box holds up to 60 letters and has a button that clears it.
- The search shows the newest 150 results with the full count and tells you to add a word.
- A tile for each chapter shows how many entries it has.
- A "Today's page" button opens the entry of today.
- A "Help" button opens the help.
- A "Story book" button opens the story book.
- A "Notebook" button opens the notebook of the game.
- The right page lists what needs your attention: urgent requests, close deadlines and tracked tasks.
- A line of key hints is shown in keyboard or VR wording.

### Lists and filters

- Quests, Plans and Leads can be filtered by Active, Completed or All.
- People can be filtered by Known, Gone or All.
- City can be filtered by Open, Decided or All.
- Events can be filtered by Recent, Older or All.
- Days can be filtered by All days, Days you acted or With a chapter.
- History can be filtered by All, Completed or Failed and cancelled.
- A town chooser limits People, City and Events to one town.
- A topic chooser limits Events to one topic.
- An "Only Day N" chip limits a list to one day and can be removed.
- Events are grouped under a heading for each day.
- Entries that need you or that you track come first under their own heading.
- Entries without a date are grouped under "Not dated".
- City entries are grouped by town, with the town you are in first.
- The council of a town stands first under the heading of its town.
- Each row shows a title of up to two lines and a status label.
- Each row shows the hour, the town, the topic and how many times it was recorded.
- A row shows a flag line when it needs you or is tracked.
- Lists show the newest entries first.
- A pager with "Previous" and "Next" shows the page number and the count of entries.
- An empty list explains why it is empty and how it fills.

### Entry pages

- An entry page shows the name of its chapter and a "Tracked" tag when you track it.
- An entry shows its title and its status.
- An entry shows a line that says how sure the record is.
- An entry shows a line that says why it needs you.
- An entry shows its source.
- An entry shows where it is, with a link to the town.
- An entry shows the people it names, with a link to each person you met.
- An entry shows the day it was received and the day and hour it happened.
- An entry shows a list of facts.
- An entry shows objectives marked as done, next, to do or failed.
- Objectives are ticked only by the game when they really happen.
- For a quest of the game the page says that the latest log entry tells you what to do next.
- An entry shows its updates from oldest to newest, with the newest marked "latest".
- A long entry is split into pages with a page number and the name of the part.
- "In this entry" buttons jump to the page where each part starts.
- Links inside an entry open other entries.
- A "Back to" button leads back along the links you followed, up to 40 steps.
- The statuses are Active, Urgent, Waiting, Reported, Confirmed, Disputed, Completed, Failed, Cancelled and Record.
- Dates read "Today", "Yesterday" or "N days ago" with the full date.
- A missing date reads "Not recorded".
- The hour is shown like 14:05 and is left out when the thing happened while you were away.
- Stored text is cleaned so that "the stranger" reads "you".
- A story without a name is titled "An unnamed story".
- A line that was recorded several times in one day is shown once with the count.

### Quests chapter

- Every active quest of the game that has a log or a known giver is listed.
- Hidden helper quests of the game are not listed.
- A quest entry shows the giver and where to find them.
- A quest entry shows each quest log message as an update.
- A quest entry shows the time left and the date of the deadline.
- A quest with less than a day left is marked urgent.
- A quest entry knows the place named in its latest log message.
- The running living story is listed with its premise, giver, cast, finished chapters and what to do now.
- A story needs your attention when its giver has the next part.
- The town mystery is listed with its town, date, suspects and the clues found so far.
- A plan that belongs to a story is listed under Quests.

### Plans chapter

- Each plan is listed with its goal and the people in it.
- A plan entry says whether it is a deed of the person, something you asked or something you agreed.
- A plan entry says what happens if the plan works.
- A plan entry shows every step as done, next, to do or could not be done.
- A plan entry shows the next step.
- A plan entry shows what the plan depends on.
- A plan entry shows progress notes.
- A plan entry shows the day the plan set out.
- A plan entry shows the hours left, and is urgent with six hours or less.
- A waiting plan has the status Waiting.
- Open promises are listed with who promised, the due date and the next step.
- A promise of yours that is due tomorrow, due today or overdue is marked urgent.
- Open promises to people who died are not listed.

### Leads chapter

- Each dungeon lead is listed as treasure or creatures in a named place.
- A lead shows who told you and from which town.
- An open lead is marked as reported and not yet confirmed.
- A lead shows the steps to travel there and to find what is inside.
- A lead you found moves to History as confirmed.

### People chapter

- Each person you met has one entry.
- Your own citizen record is not listed as a person.
- A person entry shows the name, race and gender.
- A person entry shows the work and the shop.
- A person entry shows where the person lives.
- A person entry shows their feeling towards you as a word and a number.
- The feeling words are devoted, friendly, neutral, unfriendly and hostile.
- A person entry shows the mood.
- A person entry shows a sweetheart or partner bond with you.
- A person entry shows the spouse.
- A person entry shows where the person is now: in town, away, injured, in jail, in hiding, taken captive, with you, dead or exiled.
- A person entry shows how many times you met and how many jobs they gave you.
- A person entry shows the plan they have with you.
- People who are dead or exiled are listed under Gone.
- A part "How they tell it" holds their own account of what passed between you.
- A part "Promises" lists what was promised and whether it is settled.
- A part "Your conversations" lists every talk still in the story log, and each one opens its day.
- A part "The last words between you" shows the end of your latest talks word for word.
- A pause is shown where you came back to a talk days later.
- A part about the person and the neighbours shows their talk with other townsfolk, marked as not said to you. They address each other by name, and a topic such as the roads sits inside the sentence.
- A part "What they remember" lists their memories of you and of what the town knows, newest first.
- A part "Their secret" appears once you learned it and says whether you spread it.
- A part "In the town's record" lists the newest 60 events that name them.
- A part "What they can do" lists the skills they really practised and what they want to learn.
- A part "Family, home and ties" lists spouse, relations, home, workplace, employer, guild and town with links.
- A part about their past shows what they told you and where a newcomer came from.
- A part "Matters that name them" lists the quests, plans, leads and council matters that name them.

### City and Council chapter

- Each town you know with a council or a purse has a council entry.
- A council entry shows the councillors, the day of election and the next election.
- A council entry shows the town purse, the food in the market with its price, the tax, the granary and the paid extra watch.
- A council entry shows whether the road is open or blocked.
- A council entry shows who is wanted.
- A council entry shows the festivals of the town.
- The exact town books are hidden until you met a councillor or sit on the council.
- A councillor you have not met is marked "(not met)" and has no link.
- The council page lists open proposals, passed proposals being carried out and decided proposals.
- The council page lists works and buildings with their progress.
- The council page lists "Skilled hands", up to twelve people known for a skill.
- The council page lists "Know-how written down" with the author, the day, the words and the readers.
- The council page lists "Classes at the guild hall".
- The council page lists the feast days, why they are kept, who founded them and when they were last held.
- The council page lists what the town remembers, newest first, with a link to each day.
- Each proposal has an entry with its kind, who proposed it, why, its cost and the votes for and against.
- A proposal shows the steps "Put to the council", "Vote" and "Carried out".
- A proposal has the status Open vote, Saving, Passed, Carried out or Rejected.
- A proposal shows every stage the council recorded.
- A proposal shows the townspeople who stood behind it.
- Each work has an entry with its kind, who it is built for, the workers, the progress and the funds.
- A work shows the steps for the permit, the money set aside and the building.
- A work has the status Awaiting permit, Building, Stalled, Built or Refused.
- A work shows the day it was begun, last worked on and finished.
- Idle councils and old passed proposals of distant towns are not counted as open.

### Events and Reports chapter

- Every line of a town journal is an event with its day, hour and topic.
- The six topics are Your doings, People and their lives, Crime, the watch, fights, Deaths and danger, Trade and money and Town talk.
- An event that the town recorded has the status "Happened".
- An event that only one person told has the status "Reported by" that person.
- An event about a threat that someone only spoke of has the status "Reported threat".
- A reported claim that clashes with confirmed town records is marked Disputed.
- An event shows what its evidence is.
- Events of the last seven days in your town and of the last two days elsewhere count as recent.
- Routine travel and trade lines of distant towns are kept under Older.
- An event page lists what else happened in that town that day.
- An event page lists other events of up to three people it names, nearest in time first.
- An event page links to its day and to the council of its town.
- Town talk about a claim of yours is listed with who you told, how often it was discussed and the view of each resident.
- A crisis is listed as happening now or over, with its start, its end and who was hit worst.
- A tracked event stays tracked when old lines are trimmed from the town journal.
- A town journal keeps its newest 320 lines.

### Day by Day chapter

- Every day with a record has an entry, and today always has one.
- A day row counts your deeds, talks, journeys, notes and town events.
- A day has the status Today, Chapter written or Recorded.
- A day page shows the story book chapter of that day.
- A day page lists what you did, with the hour.
- A day page lists your conversations, each with a link to the person.
- A day page lists where you went.
- A day page lists notes and results.
- A day page lists what happened in each town, with the hour.
- Town lines with no hour happened while you were away and come first.
- On a day with more than 60 town lines, the towns you were in are listed in full and the others get a link.
- A town part shows the last 40 lines and a link to all events of that day in that town.
- The story log behind the days keeps 2400 lines.

### History chapter

- Results of finished plans are listed as completed, failed or cancelled, with what came of it.
- Ended stories are listed with their chapters and outcome.
- Finished quests of the game are listed as completed or ended.
- Settled promises are listed.

### Actions on an entry

- "Track task" pins an open entry, and "Stop tracking" removes the pin.
- Tracked entries are saved with the game.
- "Show location" opens the travel map on a place you have discovered.
- "Guide me there" puts a marker on a building or a works plot in the town you are in while you are outside.
- "Mark" puts a marker on a person who is in the same town while you are outside.
- A person who is dead, away, jailed or exiled cannot be marked.
- "Show on town map" opens the town map while you are outside.
- "View source" opens a sheet that says where the entry comes from, how sure it is, when it was received, when it happened and how it was recorded.
- "Start now" starts a waiting plan.
- "Give up" ends a plan after a Yes or No question, and the person will remember it.
- "Walk away" ends a story after a Yes or No question.
- "Open case" opens the mystery window with the clues, the suspects and the choice to accuse one.
- An action that cannot be used is listed with the reason.
- The travel map hand-over also works with the Travel Options map.

### Mouse, keys and controller

- A left click chooses a row, a link or a button.
- A right click goes back one step.
- One notch of the mouse wheel turns one page of the entry or the list under the mouse.
- A scroll bar can be dragged.
- The arrow keys, Tab and Shift+Tab move the focus, which has an outline.
- Enter, Space or controller A chooses the focused item.
- Escape or controller B goes back one step and then closes the book.
- Backspace goes back one step and never closes the book.
- Page Up and Page Down turn pages.

### VR

- In VR the laser and the trigger work as the mouse and its click.
- In VR the grip or the B button goes back.
- In VR moving a stick up or down scrolls or turns pages.
- In VR a flick of a stick left or right goes to the previous or next chapter.
- In VR the on-screen keyboard appears for the search box.

### Notes and the notebook

- Notes from NPC Minds are written into the notebook of the game in one shape.
- Each note has the date and town, a highlighted topic line and the whole text.
- The same notes go into the story log, so they show on the page of their day.

### Story book

- Every day of play becomes a chapter of your own story book.
- A chapter is written from what really happened: town journals, deeds, talks, journeys and notes.
- With AI a chapter is prose of 200 to 420 words with a short title.
- The AI is told to tell every event in order and never to invent outcomes, deaths or names.
- The AI is given the chapter before so the story reads on.
- Without AI, or when the AI fails, a chapter is a plain chronicle told town by town.
- A plain chronicle is marked as such.
- A chapter uses up to 70 events of a day, and what you lived through comes before what towns did while you were away.
- On a new day chapters are written for up to six past days that have none.
- A chapter is written again when more happened on its day.
- A screen message tells you when a chapter was written or updated.
- The story book window has "Today so far", which lists what happened today as it happens.
- The story book window has "Read the whole book".
- The story book window has "Write today's pages now".
- The story book window says when the chronicler is writing.
- The story book window lists the chapters, newest first, with day, date and title.
- "Export the story to a text file" saves the whole story as a text file named after your character.
- Each export replaces the file with the newest story.
- The export also holds days that are not yet a chapter and today so far.

### Help

- The help window has 16 topics.
- The help topics are "Getting started"; "Talking to people"; "What they do for you"; "Plans - doing things together"; "Stories and quests"; "Romance, dates and family"; "Journal, story book, notes"; "Reputation and town talk"; "Persuade, bribe, monsters"; "Crime, the watch, fights"; "Secrets, letters, rivals"; "Mysteries and crises"; "Money and investing"; "Companions and morale"; "Settings, cost, memory"; and "Things to try".
- The help shows the real names of the keys you have set.

### Task list and town journals

- "Your plans" in the F10 window opens a task list when you have a plan.
- The task list groups tasks as Your stories, Plans with townsfolk, Jobs, Mystery, Promises, Dungeon leads and Finished lately.
- Each group has a line that explains it.
- Overdue tasks are shown in orange with a mark.
- "Finished lately" shows the last eight finished tasks in grey.
- A task page shows who gave the task, where to find them, when it is due and what to do now.
- A task page shows the steps, with done steps grey and struck through.
- A task page shows what happened so far, or the quest log for a job.
- A task page shows what came of a finished task.
- A task page has buttons for the next page, Start now, Give up, Open case, Mark the giver and Back.
- The task list links to Help, the Story book, Today so far and the notes, stories and town journals.
- The notes page lists your notes by day, newest first.
- The stories list marks the running story and opens each story with what to do now and every chapter.
- The town journals list puts the town you are in first.
- A town journal can be read as everything day by day or by one of the six topics, each with a count.
- "About this town" shows the region, what the town thinks of you, how many people you know there and how much is recorded.
- "About this town" says until when the town shuns you after it drove you out.
- "City overview" shows the record of a town by subject.
- The city overview subjects are At a glance, Treasury and market, What the town owns, The council and its decisions, Built by the council, Built by citizens, The people, Families and bonds, City registry, Town hall, Safety and the watch and Chronicle of the town.
- The city overview is an inspection view that shows more than your character knows.
- Townsfolk know their town journal and tell you what happened in their own words.

### Tests

- A launch option opens the journal by itself and steps through every chapter, entry page, link and search for checking.
- A second launch option does the same in a small window to check the one-page book.
- A launch option walks into the Fighters Guild, joins, takes a real contract through talk and asks the trainer for training, for checking.
- One of the town's own people may secretly be of the region's vampire house: every few nights they feed on a sleeping neighbour, who wakes ill with wounds at the neck, and a night guard who sees them three times names them and they flee the town.
- When a coven of the region gathers by night, the town's own herbalists, alchemists and curious loners go out to it in secret and learn lore, a sharp neighbour may see one slip out, and word of the gathering reaches the town as hearsay.
- Every report and witness in the town's court is written into the region's book of evidence, a file already held on someone weighs on their next case, and a guilty verdict is sentenced lighter or heavier by how that region's courts look on the deed.
- When a company of townsfolk comes back beaten from a guild contract, the survivors know first-hand what still holds that dungeon, and telling the player makes it a real lead with the creatures really inside.
- The player's own stories with the townsfolk lean toward one greater tale drawn for that character (a premise, a mystery, a threat and two powers), and a story that ends is written into the history of the land.
- The World Builder is the player's own tool on Scroll Lock (Pause for its test mode, so F8 and F9 stay the game's), and what the player builds or takes down in a town goes into that town's record and news and is remembered by townsfolk.
- A trader's chance of being robbed on a trip follows how settled or savage the country along that road is, and merchants, guards, hunters and travellers know which of their roads cross dangerous country.
- Living World Settlements: every town building stays as it is, and the dungeons, ruins and graveyards near the player get the pack's exteriors (a place called a Nest looks like one), one place at a time as the player travels, so loading is not slowed.
- Living World NPC Foundry: every grown townsperson has small ways of their own from the pack's character sheet (a habit, a taste, a dislike, the god of their people and a saying that fits the kind of person their traits make them), and nobody is placed by the pack.
- Living World Actor AI: whether a townsperson whose life is threatened stands and fights or runs is no longer a fixed brave-or-not; it follows the pack's rule, a sum of their courage, caution, present fear, illness and remembered danger, and a shaken person knows it in talk.
- Living World Denizens: inside a tavern, temple, shop, guildhall, palace or home the player now and then overhears one of the town's own people who really stands in that room, telling real town talk, each thing once per visit; the pack's own crowd stays out.
- Towns within three map squares of the player get their people before the player arrives, one town every few seconds, made exactly as the arrival census makes them (same key, name and house), so arriving makes nobody twice.
