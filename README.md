
### 2. Wave

**Expected value**  
With A = 0.15 m, f = 0.25 Hz, and λ = 24 m, the expected displacement ranges from −0.15 to +0.15 m, the period is T = 1/f = 4.00 s, and adjacent crests are 24.00 m apart. The tolerance for the extrema and period is 2%. The tolerance for crest spacing is 6.25%, equivalent to one 1.50 m grid step.

**Measurement**  
The sampled values reached −0.14999093 and +0.14999093 m. Two peaks occurred at 2.993 and 6.993 s. Adjacent crests at −16.5 and 7.5 m were 24.00 m apart. In Unity, the `WaveMatchesAmplitudePeriodWavelengthAndRenderedMesh` test measures the vertices of the generated mesh over nine seconds.

**Comparison**  
The error for each extremum was 0.006%. The model gave an error of 0.000% for both the period and the crest spacing. All three quantities were within tolerance.

### 3. Hooke’s law

**Expected value**  
The rope has six nodes, with the top node fixed. With a mass of 5 kg per movable node, k = 3,000 N/m, and g = 9.81 m/s², the top link extends by (6 − 1) × 5 × 9.81 / 3,000 = 0.08175 m. The bottom link extends by 0.01635 m. After the anchor moves sideways by 0.75 m, the extensions should return to the same values. The tolerance is 5% for the top link and 15% for the remaining links.

**Measurement**

| Link from the top | Reference, m | Before displacement, m | After displacement, m |
| --- | ---: | ---: | ---: |
| 1 | 0.08175 | 0.08174629 | 0.08175651 |
| 2 | 0.06540 | 0.06539659 | 0.06540558 |
| 3 | 0.04905 | 0.04904717 | 0.04905415 |
| 4 | 0.03270 | 0.03269798 | 0.03270265 |
| 5 | 0.01635 | 0.01634894 | 0.01635117 |

The `RopeReturnsToEquilibriumAndSupportsCrateWeight` test holds the drone in place, measures the actual link lengths, and repeats the measurement after moving the anchor sideways.

**Comparison**  
The largest error in the model across all links before and after the shift was 0.0086%. The link lengths remained in the same order. After 14 s of settling with the anchor displaced, the rope tip lagged by 0.0012 m along the X axis, and the maximum node speed was 0.0092 m/s.

### 4. Drone

**Expected value**  
For a 30 kg drone body with the rope removed and no W/S input, the vertical thrust is mg = 294.30 N. Tilting along both axes at once gives an angle of 28.28° and a total thrust of mg / cos θ = 334.20 N. The thrust tolerance is 2%. The maximum deviation from the target altitude over 1 s is 0.05 m. The drone is expected to dip briefly when it picks up cargo. The criteria for detecting a dip are an altitude drop of at least 0.01 m and a minimum vertical velocity below −0.02 m/s. After 8 s, the allowable altitude error is 0.10 m.

**Measurement**  
In the model without a rope, diagonal tilt produced 334.20 N of thrust and 0.000 m of altitude drift. In a separate model with an instantaneous load increase of 490.50 N, the drone dipped by 0.1364 m, its minimum vertical velocity was −0.5123 m/s, and the remaining altitude error after 8 s was 0.000046 m. The Unity tests are `DroneTiltsWithoutLosingAltitudeAndMovesOnBothAxes` and `DroneDipsAndRecoversAfterAttachingCargo`. The second test uses the in-game magnet and a 50 kg crate.

**Comparison**  
The calculated thrust differs from the measured thrust in the model by 0.000% at the precision shown. Both models met the altitude criteria. The step increase in load tests the controller’s response. Picking up an in-game crate in Unity produces its own tension and altitude profiles over time.

### 6. Tension and rope failure

**Expected value**  
With a 50 kg crate suspended in the air and five movable nodes with a combined mass of 25 kg, the tension at the top is (50 + 25) × 9.81 = 735.75 N. The tolerance is 3%. At the normal limit of 2,200 N, the rope can support the load at rest. The boundary test uses a limit of 128 N and applies forces of 64, 128, and 192 N. The link should break only at 192 N.

**Measurement**  
The model with the suspended crate measured 735.73353 N. In a separate threshold check, the link held at 64 and 128 N and broke at 192 N. In Unity, `RopeReturnsToEquilibriumAndSupportsCrateWeight` measures tension in the top link once the magnet has picked up the crate and it is suspended in the air. `RopeLinkBreaksAboveButNotAtItsLimit` reproduces all three test values, and `RopeBreakShowsCauseAfterDelayAndRestarts` checks the transition to Game Over.

**Comparison**  
The tension error with the crate was 0.00224%, within the 3% tolerance. All three outcomes in the threshold model matched expectations.
