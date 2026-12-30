       Release Notes for Version 05.01.02 of the J1699-5 software


This release includes the requirements of version 5.1 of the J1699-5 document,
with the exceptions identified in the Work Status spreadsheet. It is intended to test vehicles in
Model Year 2025 and beyond, that are compliant with SAE J1979-2 and J1979-3


NOTES:
 - Slow PCs/J2534 devices may cause false vehicle failures!
 - This release only supports the 0404 version of the J2534 API!
 - J2534 Interfaces that do not support all of the protocols being tested will result in the vehicle failing J1699-5.
 - To avoid false failures during the CARB Drive Cycle, do NOT operate the vehicle at exactly 25 MPH (40KM/H).

!!!!NEW NOTE!!!!
 - Command Prompt for Window must be at least 33 rows tall
   Windows 10 and earlier: Right click Command Prompt Title Bar, Left click Properties, Left click Layout Tab, Set Window Size Height to at least 33 (Screen Buffer Size Height should be significantly larger).
   Windows 11: Right click Command Prompt Title Bar, Left click Settings, Scroll Down to Launch Size, On the right-hand side, Left click Drop Down Menu Arrow, Set Rows to at least 33.



Some of the major differences from J1699-3:
	The application only attempts to connect to ISO15765 11-bit and ISO15765 29-bit protocols for ICE vehicles, for ZEVs DoIP will also be checked.
	Only US vehicles and evaluations are currently implemented.


Some of the variances from the latest J1699-5 spec:
	Some tests which were in J1699-3 but not currently in J1699-5 are still run (e.g., vehicle state checks, etc.).


User Notes:
For Tests 10 and 11, only DTCIUMPR and DTCSMAD (SID $19 subfunc $1A ExtData $91 and $93) which also have IM Readiness assigned (SID $19 subfunc $56) are requested and logged.
 
During the Manufacturers Specific Drive Cycle test, the data page (screens of IM Readiness, IPT, RG IUMPR/SMAD data) can be changed by pressing Right Arrow (next higher page) and Left Arrow (next lower page).
The currently requested ECU is at the top next to Test Status and the IUMPR or SMAD Extended Data and it's place in the full list (x of xx) and number of passes through the whole list
is printed just below that. 


Version 05.01.02 adds the following features:
Issue #     Description
5-10209     Need to support RJ45-to-J1962 cable.
5-10402     add elapsed time display
5-10481     Finished logging decode for DIDs $F4DD-E1, $F506-45, and $F8B5-E5.
5-10486	    J1699-5 must WARN if IUMPR/SMAD Extended Data DTCs has the same DTC in multiple RGIDs.
5-10489	    Test 10.3 - Decode the $19 $1A $91 (IUMPR DTC List) and $19 $1A $93 (SMAD DTC List) after each ECU response, rather than waiting to the end of all ECU responses (as V05.01.00 is currently doing).
5-10490     Test 5.10 - Evaluation criteria for DID $F44E must be 'FAIL if greater than 5 minutes' (for Test 5.10 only).


Version 05.01.02 fixes the following issues:
Issue #     Description
5-10425     Tests 6.4, 7.4, 8.4, 9.5 - There should be no evaluation of DID content (e.g., ranges, etc.).  Don' log warnings.
5-10509     Test 5.20 VerifyReservedServices() is not part of the requirements and should be removed.
5-10511     Fix usec/msec time conflicts
5-10513     PIDTable.h lists DID $F4B1 as 7-bytes, but it is actually defined to be 6-bytes. 
5-10518     Add newline at end of "Engine is off, when it should be running." user error so that next entry is on the next line instead of continuing on the same line.
