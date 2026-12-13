# Runtime
Contract.cs is engine independent. Relay composes Station, Geometry, Mote and Controls through partial class files. The model is reconstructed from slot IDs on each edit. IDs 0/1/2 mean empty/first/second. Profile version 1 uses JSON in PlayerPrefs on edits and delivery. A fresh run resets energy without dropping parts. The UI currently uses English literals. No backend or sign-in.
