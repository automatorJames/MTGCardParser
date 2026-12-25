// What each town is known for: something large in the middle of it that no other town of its land's few has, which is how one remembers where one is. How they look is in
// art/towns/boasts, and what moves about them in render/shows/towns.ts, both by the same number.

export interface Boast {
  name: string
  /** How high its name hangs. */
  tall: number
  prompt?: string
  lines: string[]
}

const say = (name: string, tall: number, prompt: string, ...lines: string[]): Boast => ({ name, tall, prompt, lines })

export const BOASTS: readonly (readonly Boast[])[] = [
  [
    say('The Carousel', 4, 'Watch the carousel', 'Eight white horses go round on the carousel, and none of them ever gets ahead.', 'A sign says \u201cONE RIDE: ONE COPPER. TWO RIDES: STILL ONE COPPER.\u201d', 'The carousel\u2019s horses are dressed like the horses of knights.'),
    say('The Polite Sunflower', 4.6, 'Greet the sunflower', 'The giant sunflower bows to you. It bows to everybody.', 'The sunflower turns away from the sun to look at you.', 'A sign says \u201cPLEASE DON\u2019T FEED THE SUNFLOWER. IT IS BIG ENOUGH.\u201d'),
    say('The Late Knight', 5, 'Look up at the clock', 'Every hour, a wooden knight comes out of the clock and rings the bell. He\u2019s always late.', 'The town clock says ten past. It\u2019s been stuck at ten past for years.', 'The clock\u2019s wooden knight rides round and round, and never falls off.'),
    say('The Bell in the Grass', 3.2, 'Knock on the bell', 'This bell was too heavy for the tower, so it stayed in the grass. A hen lives inside it.', 'You knock on the bell. It hums for a long time.', 'A hen looks out from under the bell. She\u2019s sitting on an egg.'),
  ],
  [
    say('The Ship That Stayed', 5.4, 'Hail the ship', 'A very high tide left this ship here sixty years ago. The crew still hope for another one.', 'The captain waves to you from the deck.', 'The ship\u2019s name is painted on the back: \u201cNEARLY OFF.\u201d'),
    say('The Town Whale', 3.6, 'Wave to the whale', 'The whale blows water into the air, and everybody nearby puts up an umbrella.', 'The whale lives here because people throw it bread.', 'The whale isn\u2019t stuck. It simply likes this town.'),
    say('The Dealer', 3.8, 'Look at its cards', 'A giant octopus is playing cards against itself, with eight hands.', 'The octopus deals another round. It\u2019s winning, and it\u2019s also losing.', 'You see one of the octopus\u2019s cards, and it quickly hides them all.'),
  ],
  [
    say('The Slow Wheel', 5.6, 'Look up at the wheel', 'A big wheel that you can ride on. One turn takes a whole evening.', 'The cabins of the wheel are made from old coffins. They\u2019re very comfortable.', 'Somebody at the top of the wheel is waving. They\u2019d like to come down.'),
    say('The Giant\u2019s Teatime', 3.8, 'Shake a finger', 'A giant stone hand sticks out of the ground, holding a teacup. The town fills the cup every afternoon.', 'The giant hand gives you a small wave.', 'You wonder where the rest of the giant is.'),
    say('The Cat', 4.6, 'Look at the cat', 'A huge stone cat. You\u2019re almost sure that it just blinked.', 'The whole town was built around this cat statue.', 'A sign says \u201cDO NOT PET THE CAT.\u201d Somebody has crossed out the \u201cNOT.\u201d'),
    say('The Lantern Tree', 4.8, 'Look up into the tree', 'There\u2019s a lantern on this tree for everybody who has moved away from the town.', 'The tree has no leaves, so the town gave it lights.', 'One of the lanterns swings, though there\u2019s no wind.'),
  ],
  [
    say('The Kettle', 4.2, 'Listen to the kettle', 'A kettle as big as a house. Anybody in town may have free tea.', 'A sign says \u201cTEA IS FREE. PLEASE DON\u2019T LIFT THE LID.\u201d', 'The giant kettle whistles, and every dog in town howls along.'),
    say('Little Ember', 3.8, 'Look at the volcano', 'The smallest volcano in the land. The town looks after it.', 'The little volcano has a fence around it, and a bucket of water beside it.', 'The little volcano goes off with a pop. Somebody is cooking a sausage on it.'),
    say('Old Thumper', 4.8, 'Watch the hammer', 'This great hammer has gone up and down since the town was founded.', 'The hammer has been hitting the same piece of iron for years. It\u2019s very flat now.', 'Thump. The ground shakes a little every time the hammer comes down.'),
  ],
  [
    say('Grandmother Snail', 4, 'Greet the snail', 'The giant snail is on her way to the next town. She left a year ago.', 'There\u2019s a little house on the snail\u2019s back, and somebody lives in it.', 'The giant snail looks at your sandwich with one eye.'),
    say('The Mushroom Choir', 3.6, 'Listen to the choir', 'Five mushrooms are singing in harmony. The smallest one always starts too early.', 'The mushrooms only know songs about rain.', 'You clap for the mushrooms, and they blush a darker red.'),
    say('The Everybody Tree', 5.8, 'Look up into the tree', 'Three families and an owl live in this tree.', 'Every window in the tree has its own ladder.', 'A child shouts down from the tree: \u201cIt\u2019s my turn on the swing next!\u201d'),
  ],
  [
    say('The Long Mill', 6, 'Watch the mill', 'The windmill turns all day, but it isn\u2019t grinding anything. The town just likes to watch it.', 'The mill\u2019s sails are patched with old curtains.', 'The windmill creaks. It needs oil.'),
    say('The Sheep on a String', 5, 'Wave to the sheep', 'The town tied a balloon to a sheep to test the wind, and now she won\u2019t come down.', '\u201cBaa,\u201d says the sheep, from high up in the air.', 'The sheep can see the whole land from up there.'),
    say('The Tall Stones\u2019 Tea', 3.8, 'Join them', 'Three standing stones are having tea at a stone table.', 'You never see the stones move, but their teacups get emptier.', 'There\u2019s an empty chair at the stones\u2019 table. You could sit down.'),
  ],
  [
    say('The Town Cloud', 4.6, 'Look at the cloud', 'It almost never rains here, so the town keeps one cloud, tied to a rope.', 'The cloud is raining on a single flower.', 'A sign says \u201cPLEASE DON\u2019T UNTIE THE CLOUD.\u201d'),
    say('The Hour', 4.8, 'Watch the sand', 'A giant hourglass. When the sand runs out, the whole town helps to turn it over.', 'Somebody has put a tiny beach chair inside the hourglass.', 'The sand takes one hour to run through.'),
    say('The Well That Wasn\u2019t', 4, 'Peer into the hole', 'The town dug here for water, and only found an old sock.', 'A bucket goes down the dry well and comes up again with a note in it. The note says \u201cNO.\u201d', 'There are huge old bones around the dry well. Nobody knows what they\u2019re from.'),
  ],
  [
    say('The Brass Hen', 4.2, 'Wind up the hen', 'A big clockwork hen. She lays a brass cogwheel every morning.', 'The brass hen pecks at the ground. Tick, peck, tick, peck.', 'There\u2019s a big key in the hen\u2019s back, and it turns by itself.'),
    say('The Marble', 4.8, 'Watch the marble', 'A marble rolls down a long track, and then a lift takes it up again.', 'People like to bet on how long the marble will take.', 'The marble has a name painted on it: \u201cKEVIN.\u201d'),
    say('The Quarrel', 4.6, 'Watch the wheels', 'Two giant cogwheels turn each other, and nobody knows which one started it.', 'The big cogwheels squeak at each other all day.', 'A sign says \u201cPLEASE KEEP YOUR HAT AWAY FROM THE WHEELS.\u201d'),
  ],
  [
    say('The Claw', 4.8, 'Watch the claw', 'A giant claw comes down to grab a toy, and misses again.', 'The claw has been trying to catch the same toy bear for years.', 'A sign says \u201cGAME OF SKILL.\u201d Somebody has added a question mark.'),
    say('The Unopened Box', 4.4, 'Look at the box', 'A humming box floats above the square. Nobody has found a way to open it.', 'Every side of the floating box says \u201cTHIS WAY UP.\u201d', 'The box was delivered to the wrong town, and nobody came back for it.'),
    say('The Magnet', 4.2, 'Hold on to your buckles', 'A giant magnet. Eleven spoons and a knight\u2019s helmet are stuck to it.', 'Your belt buckle pulls you toward the magnet.', 'The town built this magnet to find one lost needle.'),
  ],
]

/** What a town has, by its land and its number among the towns there. */
export const boastOf = (region: number, nth: number): Boast => BOASTS[region][nth % BOASTS[region].length]
