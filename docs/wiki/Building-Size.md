# Which truck goes where?

Below every building kind you tick, there are two sliders: **Max. frontage** and **Max. depth**.

- **Frontage** = how many squares wide the lot is along the road.
- **Depth** = how many squares the lot goes back from the road.
- **0** = no limit: all buildings of this kind.

After installing, shops, offices and homes are ticked with frontage 2 and depth 0. All other kinds are not
ticked: they get small and big trucks as in the base game.

A building gets small trucks if it is within **both** limits.

| Building (frontage x depth) | Frontage 2, depth 0 (default) | Frontage 3, depth 0 | Frontage 3, depth 2 | Frontage 0, depth 0 |
|---|---|---|---|---|
| 2x2 | small truck | small truck | small truck | small truck |
| 3x2 | big truck | small truck | small truck | small truck |
| 3x6 (small shop, car park behind it) | big truck | small truck | big truck | small truck |
| 4x2 | big truck | big truck | big truck | small truck |
| 6x6 | big truck | big truck | big truck | small truck |

**Small truck** = without trailer. **Big truck** = semi-trailer.

## Good to know

- "Big truck" means the game decides as it does without the mod. Small orders still come with a small truck.
- Some goods only exist on big trucks: grain, vegetables, wood, livestock, cotton, fish, minerals, metals, steel,
  machinery and vehicles. They always come with a big truck, for example vehicles for a car dealer.
- The mod looks at both ends of a trip: the building the truck belongs to and the building it drives to. One of
  them within the limits is enough.
- A small truck carries less, so it comes more often. Companies order only what fits into it and order again
  when they need more.
- 3x2 and 2x3 are different buildings: the first number is always the side along the road.
- Buildings keep their lot when they level up, so your setting stays valid for them.
- Normal zoned buildings are at most 6x6. With 6 / 6, all of them get small trucks, but larger special buildings
  still get big ones. With 0 / 0, the larger ones are covered as well.
- Industry makes the game harder. With it ticked, factories get plastics and timber in delivery vans
  (4000 instead of 25000), so about five times as many trips. In a one-hour test no factory ran out, but they
  kept about half as much in stock and the industrial streets got busier. Industry is off by default.
