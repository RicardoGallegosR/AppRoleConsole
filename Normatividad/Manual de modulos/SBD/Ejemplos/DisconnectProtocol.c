/*******************************************************************************
********************************************************************************
**  SAE J1699-5 Vehicle OBD II Compliance Test Cases Source Code
**
**   Copyright (C) 2022
**
**  ****************************************************************************
**
**  This source code is intended to run the tests described in
**  the SAE J1699-5 document in an automated manner, when compiled
**  and used with an SAE J2534-compatible pass-thru device.
**
**  File j1699.c contains information on building and running this test.
**
********************************************************************************
*******************************************************************************/

#include <stdio.h>    // C Library input and output declarations
#include <stdlib.h>   // C Library general function declarations
#include <time.h>     // C Library time and date declarations
#include <windows.h>  // Windows API declarations
#include "j2534.h"    // j1699 project j2534 declarations
#include "j1699.h"    // j1699 project general declarations


extern int CloseSockets ( void );


/*******************************************************************************
**
**  Function:  DisconnectOBDProtocol
**
**  Purpose:   Disconnect a protocol
**
*******************************************************************************/
STATUS DisconnectOBDProtocol ( void )
{
	STATUS eRetVal;
	STATUS eRetCode = PASS;


	if ( !gbDirectEthernet )
	{
		// Turn off all filters and periodic messages before disconnecting
		if ( gstUserInput.eEnergyType != ZEV ||
		     (gProtocolIdx != OBD_ZEV_MAX_PROTOCOLS &&  // gProtocolIdx is equal to OBD_ZEV_MAX_PROTOCOLS if a protocol was not found
		      gstProtocolList[gProtocolIdx].eProtocolTag != DOIP_NDIS_I &&
		      gstProtocolList[gProtocolIdx].eProtocolTag != DOIP_I) )
		{
			if ( (eRetVal = PassThruIoctl ( gstProtocolList[gProtocolIdx].ChannelID,
			                                CLEAR_MSG_FILTERS,
			                                NULL,
			                                NULL )) != STATUS_NOERROR )
			{
				// If determining protocol,
				// don't print to the screen j2534 device error caused by incorrect number of ecus entered by user
				if ( eRetVal == ERR_DEVICE_NOT_CONNECTED &&
				     gbProtocolDetermined == FALSE )
				{
					Log ( J2534_FAILURE, SCREENOUTPUTOFF, LOGOUTPUTON, NO_PROMPT,
					      "%s returned %ld",
					      "PassThruIoctl(CLEAR_MSG_FILTERS) (Disconnect, Protocol Not Determined)",
					      eRetVal );
				}
				else
				{
					Log ( J2534_FAILURE, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
					      "%s returned %ld",
					      "PassThruIoctl(CLEAR_MSG_FILTERS) (Disconnect, Protocol Determined)",
					      eRetVal );
				}
				eRetCode = FAIL;
			}
		}

		StopPeriodicMsg ( FALSE );

		// Disconnect protocol
		if ( (eRetVal = PassThruDisconnect ( gstProtocolList[gProtocolIdx].ChannelID )) != STATUS_NOERROR )
		{
			// If determining protocol,
			// don't print to the screen j2534 device error caused by incorrect number of ecus entered by user
			if ( (eRetVal == ERR_DEVICE_NOT_CONNECTED ||
			      gstProtocolList[gProtocolIdx].ChannelID == 0) &&
			     gbProtocolDetermined == FALSE )
			{
				Log ( J2534_FAILURE, SCREENOUTPUTOFF, LOGOUTPUTON, NO_PROMPT,
				      "%s returned %ld",
				      "PassThruDisconnect (Incorrect number of ECUS)",
				      eRetVal );
			}
			else
			{
				Log ( J2534_FAILURE, SCREENOUTPUTON, LOGOUTPUTON, NO_PROMPT,
				      "%s returned %ld",
				      "PassThruDisconnect",
				      eRetVal );
			}
			eRetCode = FAIL;
		}
	}

	if ( (gbDirectEthernet == TRUE ||
	      gstUserInput.eEnergyType == ZEV) &&
	      (gstProtocolList[gProtocolIdx].eProtocol == DOIP_NDIS_I ||
	       gstProtocolList[gProtocolIdx].eProtocol == DOIP_I) )
	{
		if ( CloseSockets ( ) != 0 )
		{
			eRetCode = FAIL;
		}
	}
	
	return eRetCode;
}
