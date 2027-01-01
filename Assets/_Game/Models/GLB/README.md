# GLB Asset Pack

Models imported by glTFast (com.unity.cloud.gltfast, in Packages/manifest.json).
They ship as .glb.b64.partNN text chunks because *.glb is a Git LFS type in this repo;
GlbRiderSetup decodes them to .glb automatically when Unity opens the
project, then Unity imports them:

- mountain_bike.glb: rigged, bones Steering, FrontWheel, RearWheel, Crank, Suspension. Clips WheelSpin, Steer, Suspension. Front toward +Z, wheels on Y=0.
- rider_character.glb: 24-bone rig. Clips Idle, RidePose, Pedal, HoverboardPose, HoverboardBalance, SwitchToHoverboard. Faces +Z, feet on Y=0, 1.82 m tall.
- hoverboard.glb: grip tape on top, thrusters underneath, long axis X.
- pine_tree_green.glb, pine_tree_snowy.glb, rock_alpine.glb, rock_canyon.glb, jump_ramp_wood.glb: environment, flat bases on Y=0.

## Wiring

1. Open the project and let Unity import the package and models.
2. Menu: RidersMobile > Setup GLB Rider, Bike And Hoverboard.
   This puts the GLB bike in BikeVisual, the GLB hoverboard in
   HoverboardVisual, adds rider_character to PlayerRig, builds
   RiderAnimator.controller from the rider clips, and attaches
   RiderAnimationDriver.
3. Optional: RidersMobile > Build Environment Prefabs From GLB.

RiderAnimationDriver reads GearSwitcher, TrickSystem and
MobileInputManager: pedalling cadence follows forward speed, steering
leans the rider and turns the Steering bone, wheels and crank spin,
hoverboard uses HoverboardBalance, gear switch plays
SwitchToHoverboard, airborne plus boost triggers the skill pose
(superman arms on bike, board grab on hoverboard).
