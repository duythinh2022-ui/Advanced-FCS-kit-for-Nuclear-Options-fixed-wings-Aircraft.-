#!/bin/bash
# copy FCS core sources from $1 (dir containing Aryx_F22E_StrikeRaptor.FCS) into fcs/
S="$1/F35C_LightningII.FCS"
rm -rf fcs; mkdir fcs
for f in FcsController AsymShared HingeFlapEffector CapacityEstimator EstimatorJob TelemetryRow ParallelFcs Allocator FcsNative Effector SurfaceEffector TvcEffector RateTraj Lpf Lpf3 AirfoilTable AsymCap CoupledCap EvalContext FcsMode SurfaceKind FlapSystem StallStagger FuelBalance Downwash BodyLift Camber LiftShape SlatAero SlatEffector Names AttribDbg; do cp "$S/$f.cs" fcs/; done


sed -i -E 's/\bprivate\b/internal/g' fcs/FcsController.cs fcs/AsymShared.cs
# 2.2.3: DragReliefMath only (the MonoBehaviour half needs the game)
python3 - "$S/DragRelief.cs" fcs/DragReliefMath.cs <<'PY'
import sys; s=open(sys.argv[1]).read(); i=s.index('\tinternal class DragRelief : MonoBehaviour'); open(sys.argv[2],'w').write(s[:i]+'}\n')
PY
# F-35C: the bench's stubs live in the Raptor bench's namespace
sed -i -e 's/F35C_LightningII\.FCS/Aryx_F22E_StrikeRaptor.FCS/g' fcs/*.cs
# F-35C: the game-side sources fly a Turbojet; the bench's engine stub is the Raptor bench's Turbofan (same fields)
sed -i -E 's/\bTurbojet\b/Turbofan/g' fcs/*.cs
# F-35C: the flap AoA drive component is the bench's responder stub
sed -i 's/public static readonly Type ResponderType = typeof(F35CFlapDrive);/public static readonly Type ResponderType = AccessTools.TypeByName("Aryx_F22E_StrikeRaptor.AryxAlphaResponder");/' fcs/FlapSystem.cs
