-- phpMyAdmin SQL Dump
-- version 5.2.1
-- https://www.phpmyadmin.net/
--
-- Host: 127.0.0.1
-- Generation Time: Sep 06, 2025 at 03:00 PM
-- Server version: 10.4.32-MariaDB
-- PHP Version: 8.2.12

SET SQL_MODE = "NO_AUTO_VALUE_ON_ZERO";
START TRANSACTION;
SET time_zone = "+00:00";


/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!40101 SET NAMES utf8mb4 */;

--
-- Database: `timetable_system`
--

-- --------------------------------------------------------

--
-- Table structure for table `clients`
--

CREATE TABLE `clients` (
  `id` int(11) NOT NULL,
  `username` varchar(100) NOT NULL,
  `password` varchar(250) NOT NULL,
  `DepartmentId` int(11) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Dumping data for table `clients`
--

INSERT INTO `clients` (`id`, `username`, `password`, `DepartmentId`) VALUES
(1, 'andrew', 'hashedpassword123', 1),
(2, 'noah', 'hashedpassword456', 2);

-- --------------------------------------------------------

--
-- Table structure for table `departments`
--

CREATE TABLE `departments` (
  `DepartmentId` int(11) NOT NULL,
  `DepartmentName` varchar(100) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Dumping data for table `departments`
--

INSERT INTO `departments` (`DepartmentId`, `DepartmentName`) VALUES
(2101, 'FMESD'),
(2102, 'Property'),
(2103, 'MIS'),
(2104, 'Admin'),
(2105, 'OR'),
(2106, 'NICU'),
(2107, 'Medical Records'),
(2108, 'Nurse Station');

-- --------------------------------------------------------

--
-- Table structure for table `jobs`
--

CREATE TABLE `jobs` (
  `id` int(11) NOT NULL,
  `Title` varchar(512) DEFAULT NULL,
  `Description` varchar(512) DEFAULT NULL,
  `StartDate` datetime NOT NULL,
  `EndDate` datetime NOT NULL,
  `BackColorHex` varchar(512) DEFAULT NULL,
  `Status` varchar(512) DEFAULT NULL,
  `DepartmentId` int(11) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Dumping data for table `jobs`
--

INSERT INTO `jobs` (`id`, `Title`, `Description`, `StartDate`, `EndDate`, `BackColorHex`, `Status`, `DepartmentId`) VALUES
(86, 'chen.nicu PMS ', 'Annual PMS in NICU by chen.', '2025-08-02 00:00:00', '2025-09-08 00:00:00', 'Yellow', 'Ongoing', 2101),
(168, 'Sample Project 2', 'Description #2', '2025-08-06 00:00:00', '2025-08-06 00:00:00', NULL, 'Completed', 2101),
(169, 'Sample Project 3', 'Description for Project Lined-Up Entry #3', '2025-08-06 00:00:00', '2025-08-06 00:00:00', NULL, 'Completed', 2101),
(170, 'Project Sample 1', 'Description #1 Project', '2025-08-01 00:00:00', '2025-08-05 00:00:00', NULL, 'Completed', 2101),
(171, 'job2', 'job2 description hahahahahahhaahaha', '2025-08-06 00:00:00', '2025-08-06 00:00:00', NULL, 'Completed', 2101),
(172, 'Title 2', 'Title 2 Description 101', '2025-08-14 00:00:00', '2025-08-15 00:00:00', 'Red', 'Completed', 2101),
(173, 'August Project #15', 'August Project #15 Description', '2025-08-14 00:00:00', '2025-08-15 00:00:00', '#CD821D', 'Completed', 2101),
(174, 'rw3r', 'oekgokegerg', '2025-08-01 00:00:00', '2025-08-01 00:00:00', '#80FF00', 'Completed', 2101),
(175, 'oiwejfiwje', 'owefjowejgwegiowegho', '2025-08-01 00:00:00', '2025-08-01 00:00:00', 'Yellow', 'Completed', 2101),
(176, 'oiwejfiwje2222', 'owefjowejgwegiowegho2222', '2025-08-01 00:00:00', '2025-08-01 00:00:00', 'Yellow', 'Completed', 2101),
(177, 'True Sample Project 1', 'Description for True Sample Project 1', '2025-08-01 00:00:00', '2025-08-01 00:00:00', 'buttonface', 'Completed', 2101),
(178, 'Preventive Maintenance', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-08-12 08:24:09', '2025-08-14 08:24:09', 'buttonface', 'Completed', 2101),
(179, 'August 16, Project #25 Edited', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-08-16 00:00:00', '2025-08-16 00:00:00', '#FF8080', 'Completed', 2101),
(180, 'Augst 11, Project #25', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-08-11 00:00:00', '2025-08-11 00:00:00', '#FF8080', 'Completed', 2101),
(181, 'August 11, Project #25', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-08-11 14:49:35', '2025-08-11 14:49:35', '#FFFF80', 'Completed', 2101),
(182, 'Augst 12, Project #25', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-08-12 00:00:00', '2025-08-12 00:00:00', '#FF80FF', 'Completed', 2101),
(183, 'August 11-14, Project #04', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-08-11 00:00:00', '2025-08-14 00:00:00', '#FF8000', 'Completed', 2101),
(184, 'August 11-14, Project #2002', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-08-11 00:00:00', '2025-08-14 00:00:00', '#FF8000', 'Completed', 2101),
(185, 'July 28 - August 1, 2025 Project #01', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-07-28 00:00:00', '2025-08-01 00:00:00', 'Blue', 'Completed', 2101),
(186, 'July 28 - August 1, 2025 Project #01', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-07-28 00:00:00', '2025-08-01 00:00:00', '#400040', 'Completed', 2101),
(187, 'July 28 - August 1, 2025 Project #01', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2025-07-28 00:00:00', '2025-08-01 00:00:00', 'Maroon', 'Completed', 2101),
(188, 'Christmas Events Duration', 'Lorem ipsum dolor sit amet, consectetur adipiscing elit...', '2024-12-25 00:00:00', '2024-12-31 00:00:00', '#0080FF', 'Completed', 2101),
(189, 'Sample Project', 'Hello', '2025-08-14 00:00:00', '2025-08-15 00:00:00', 'buttonface', 'Completed', 2101),
(190, 'Try Project', 'Try Project Description', '2025-08-02 00:00:00', '2025-08-02 00:00:00', 'buttonface', 'Completed', 2101),
(191, 'Try Project', 'Try Project Description', '2025-08-02 00:00:00', '2025-08-02 00:00:00', '#FF0080', 'Completed', 2101),
(192, 'ICHIT4N', 'ICH1T4N Job Description, Lorem ipsum dolor sit amet...', '2025-09-01 00:00:00', '2025-09-05 00:00:00', '#FF0080', 'Ongoing', 2101),
(193, 'KOMPOSIS1', 'KOMPOSIS1 Job Description, Lorem ipsum dolor sit amet...', '2025-09-02 00:00:00', '2025-09-04 00:00:00', 'Yellow', 'Ongoing', 2101),
(194, 'chen.FMESD PMS', 'chen.FMESD Preventive Maintenance Description, an annual PMS in short. Note that this is a sample description only and a job/project title.', '2025-09-03 00:00:00', '2025-09-03 00:00:00', '#004080', 'Ongoing', 2101),
(195, 'Network Upgrade', 'Upgrade backbone switches in main office', '2025-09-02 09:00:00', '2025-09-04 18:00:00', '#0080FF', 'Completed', 2101),
(196, 'Software Deployment', 'Rollout new payroll system v2.0', '2025-09-05 08:00:00', '2025-09-07 17:00:00', '#FF8000', 'Ongoing', 2101),
(197, 'Database Migration', 'Migrate HR database to cloud platform', '2025-09-08 10:00:00', '2025-09-12 18:00:00', '#400040', 'Planned', 2101),
(198, 'Server Patch Update', 'Apply critical security patches', '2025-09-03 09:00:00', '2025-09-03 14:00:00', 'Yellow', 'Completed', 2101),
(199, 'Website Redesign', 'Modernize UI and improve SEO', '2025-09-15 08:00:00', '2025-09-25 18:00:00', '#FF0080', 'Ongoing', 2101),
(200, 'Annual Fire Drill', 'Conduct fire evacuation training', '2025-09-18 15:00:00', '2025-09-18 16:00:00', '#00CC66', 'Completed', 2101),
(201, 'Printer Servicing', 'Replace toner and service printers', '2025-09-10 09:00:00', '2025-09-10 12:00:00', 'Red', 'Completed', 2101),
(202, 'Backup Validation', 'Test data recovery procedures', '2025-09-14 09:00:00', '2025-09-14 12:00:00', '#CD821D', 'Ongoing', 2101),
(203, 'Mobile App Release', 'Launch company mobile app v1.2', '2025-09-20 08:00:00', '2025-09-22 17:00:00', '#FF8080', 'Planned', 2101),
(204, 'Training Workshop', 'Cybersecurity best practices training', '2025-09-12 13:00:00', '2025-09-12 16:00:00', '#808080', 'Completed', 2101),
(205, 'System Audit', 'Audit user accounts and permissions', '2025-09-07 09:00:00', '2025-09-09 17:00:00', '#008080', 'Completed', 2101),
(206, 'Asset Tagging', 'Label and catalog all new IT assets', '2025-09-11 08:30:00', '2025-09-12 17:00:00', '#800000', 'Completed', 2101),
(207, 'Email Migration', 'Move corporate email to Exchange Online', '2025-09-22 09:00:00', '2025-09-24 18:00:00', '#FF00FF', 'Ongoing', 2101),
(208, 'Server Rack Upgrade', 'Install new power and cooling system', '2025-09-06 09:00:00', '2025-09-08 18:00:00', '#000080', 'Completed', 2101),
(209, 'Helpdesk Refresh', 'Implement new ticketing system', '2025-09-16 08:00:00', '2025-09-20 18:00:00', '#FFAA00', 'Planned', 2101),
(210, 'Cloud Backup Setup', 'Enable automated daily backups', '2025-09-23 08:00:00', '2025-09-24 18:00:00', '#336600', 'Completed', 2101),
(211, 'IT Policy Update', 'Review and distribute updated policies', '2025-09-04 08:00:00', '2025-09-04 17:00:00', '#663399', 'Completed', 2101),
(212, 'Data Center Relocation', 'Move servers to new building', '2025-09-27 09:00:00', '2025-09-30 18:00:00', '#000000', 'Planned', 2101),
(213, 'WiFi Expansion', 'Install new access points', '2025-09-13 08:30:00', '2025-09-14 17:30:00', '#33CCCC', 'Completed', 2101),
(214, 'Disaster Recovery Drill', 'Simulate power outage recovery', '2025-09-28 09:00:00', '2025-09-28 12:00:00', '#FF3300', 'Ongoing', 2101),
(215, 'Software Training', 'Provide Excel advanced training', '2025-09-09 13:00:00', '2025-09-09 16:00:00', '#666666', 'Completed', 2101),
(216, 'Document Digitization', 'Scan and archive old files', '2025-09-21 08:00:00', '2025-09-23 18:00:00', '#0099CC', 'Completed', 2101),
(217, 'Patch Management', 'Automated patch system rollout', '2025-09-19 08:00:00', '2025-09-20 17:00:00', '#800080', 'Completed', 2101),
(218, 'Project Kickoff', 'Kickoff meeting for ERP upgrade', '2025-09-25 10:00:00', '2025-09-25 12:00:00', '#CC6600', 'Planned', 2101),
(219, 'VPN Expansion', 'Add new VPN capacity for remote workers', '2025-09-26 08:00:00', '2025-09-27 18:00:00', '#003366', 'Ongoing', 2101),
(220, 'Printer Upgrade', 'Deploy new multifunction printers', '2025-09-29 09:00:00', '2025-09-29 17:00:00', '#990000', 'Completed', 2101),
(221, 'Work From Home Policy', 'Introduce updated guidelines', '2025-09-17 08:00:00', '2025-09-17 17:00:00', '#339933', 'Completed', 2101),
(222, 'Power Generator Test', 'Monthly power generator check', '2025-09-30 10:00:00', '2025-09-30 12:00:00', '#FF9999', 'Completed', 2101),
(223, 'Internal Audit', 'Quarterly IT audit', '2025-10-01 09:00:00', '2025-10-03 18:00:00', '#9966CC', 'Ongoing', 2101),
(224, 'New Hire Orientation', 'Orientation session for IT interns', '2025-10-02 08:00:00', '2025-10-02 12:00:00', '#6699FF', 'Completed', 2101),
(225, 'VoIP System Upgrade', 'Upgrade phones to VoIP', '2025-10-05 08:00:00', '2025-10-06 17:00:00', '#FF6600', 'Planned', 2101),
(226, 'Quarterly Maintenance', 'Routine maintenance of hardware', '2025-10-07 08:00:00', '2025-10-07 17:00:00', '#330000', 'Completed', 2101),
(227, 'Team Building', 'IT Department bonding activity', '2025-10-04 09:00:00', '2025-10-04 17:00:00', '#00FF99', 'Completed', 2101),
(228, 'Power Upgrade', 'Replace UPS systems', '2025-10-08 08:00:00', '2025-10-10 18:00:00', '#003300', 'Planned', 2101),
(229, 'AntiVirus Rollout', 'Deploy new antivirus software', '2025-10-09 09:00:00', '2025-10-09 17:00:00', '#999999', 'Completed', 2101),
(230, 'ERP Upgrade Phase 2', 'Continue ERP implementation', '2025-10-11 08:00:00', '2025-10-15 18:00:00', '#FF3300', 'Ongoing', 2101),
(231, 'Laptop Refresh', 'Distribute laptops to employees', '2025-10-12 08:00:00', '2025-10-13 17:00:00', '#009933', 'Completed', 2101),
(232, 'Server Backup Migration', 'Move backups to offsite location', '2025-10-14 09:00:00', '2025-10-14 12:00:00', '#0066CC', 'Completed', 2101),
(233, 'Mobile Policy Update', 'Update mobile usage policy', '2025-10-15 08:00:00', '2025-10-15 17:00:00', '#FFCC00', 'Completed', 2101),
(234, 'Network Security Audit', 'Full penetration testing', '2025-10-16 08:00:00', '2025-10-18 18:00:00', '#660066', 'Planned', 2101),
(235, 'Datacenter Cooling Test', 'Test cooling and airflow systems', '2025-10-19 09:00:00', '2025-10-19 12:00:00', '#00CCCC', 'Completed', 2101),
(236, 'Knowledge Sharing', 'Weekly IT tech talk', '2025-10-20 14:00:00', '2025-10-20 15:00:00', '#3333FF', 'Completed', 2101),
(237, 'ERP Training', 'Train finance staff on ERP system', '2025-10-21 09:00:00', '2025-10-21 12:00:00', '#993333', 'Completed', 2101),
(238, 'Incident Response Drill', 'Simulated cyberattack response', '2025-10-22 08:00:00', '2025-10-22 11:00:00', '#FF6699', 'Ongoing', 2101),
(239, 'Database Tuning', 'Optimize queries and indexes', '2025-10-23 09:00:00', '2025-10-23 17:00:00', '#6666FF', 'Completed', 2101),
(240, 'Cloud Billing Review', 'Analyze cloud cost efficiency', '2025-10-24 08:00:00', '2025-10-24 17:00:00', '#9900CC', 'Completed', 2101),
(241, 'System Monitoring Upgrade', 'Implement new monitoring tools', '2025-10-25 09:00:00', '2025-10-27 18:00:00', '#FF9966', 'Planned', 2101),
(242, 'User Training Session', 'Train staff on collaboration tools', '2025-10-26 13:00:00', '2025-10-26 15:00:00', '#444444', 'Completed', 2101),
(243, 'Data Classification', 'Tag and classify sensitive data', '2025-10-28 09:00:00', '2025-10-28 12:00:00', '#00FFCC', 'Completed', 2101),
(244, 'Printer Relocation', 'Move printers to new offices', '2025-10-29 08:00:00', '2025-10-29 12:00:00', '#FF0000', 'Completed', 2101),
(245, 'WiFi Survey', 'Perform wireless coverage survey', '2025-10-30 09:00:00', '2025-10-30 12:00:00', '#3399FF', 'Completed', 2101),
(246, 'Network Upgrade', 'Upgrade backbone switches in main office', '2025-08-05 09:00:00', '2025-08-07 18:00:00', '#0080FF', 'Completed', 2101),
(247, 'Software Deployment', 'Rollout new payroll system v2.0', '2025-08-12 08:00:00', '2025-08-15 17:00:00', '#FF8000', 'Ongoing', 2101),
(248, 'Database Migration', 'Migrate HR database to cloud platform', '2025-09-02 10:00:00', '2025-09-06 18:00:00', '#400040', 'Planned', 2101),
(249, 'Server Patch Update', 'Apply critical security patches', '2025-08-08 09:00:00', '2025-08-08 14:00:00', 'Yellow', 'Completed', 2101),
(250, 'Website Redesign', 'Modernize UI and improve SEO', '2025-09-10 08:00:00', '2025-09-20 18:00:00', '#FF0080', 'Ongoing', 2101),
(251, 'Annual Fire Drill', 'Conduct fire evacuation training', '2025-08-22 15:00:00', '2025-08-22 16:00:00', '#00CC66', 'Completed', 2101),
(252, 'Printer Servicing', 'Replace toner and service printers', '2025-09-03 09:00:00', '2025-09-03 12:00:00', 'Red', 'Completed', 2101),
(253, 'Backup Validation', 'Test data recovery procedures', '2025-08-18 09:00:00', '2025-08-18 12:00:00', '#CD821D', 'Ongoing', 2101),
(254, 'Mobile App Release', 'Launch company mobile app v1.2', '2025-09-12 08:00:00', '2025-09-14 17:00:00', '#FF8080', 'Planned', 2101),
(255, 'Training Workshop', 'Cybersecurity best practices training', '2025-08-28 13:00:00', '2025-08-28 16:00:00', '#808080', 'Completed', 2101),
(256, 'System Audit', 'Audit user accounts and permissions', '2025-09-05 09:00:00', '2025-09-06 17:00:00', '#008080', 'Completed', 2101),
(257, 'Asset Tagging', 'Label and catalog all new IT assets', '2025-08-14 08:30:00', '2025-08-15 17:00:00', '#800000', 'Completed', 2101),
(258, 'Email Migration', 'Move corporate email to Exchange Online', '2025-09-18 09:00:00', '2025-09-19 18:00:00', '#FF00FF', 'Ongoing', 2101),
(259, 'Server Rack Upgrade', 'Install new power and cooling system', '2025-08-20 09:00:00', '2025-08-22 18:00:00', '#000080', 'Completed', 2101),
(260, 'Helpdesk Refresh', 'Implement new ticketing system', '2025-09-08 08:00:00', '2025-09-12 18:00:00', '#FFAA00', 'Planned', 2101),
(261, 'Cloud Backup Setup', 'Enable automated daily backups', '2025-08-25 08:00:00', '2025-08-25 18:00:00', '#336600', 'Completed', 2101),
(262, 'IT Policy Update', 'Review and distribute updated policies', '2025-09-01 08:00:00', '2025-09-01 17:00:00', '#663399', 'Completed', 2101),
(263, 'Data Center Relocation', 'Move servers to new building', '2025-09-24 09:00:00', '2025-09-28 18:00:00', '#000000', 'Planned', 2101),
(264, 'WiFi Expansion', 'Install new access points', '2025-08-30 08:30:00', '2025-08-30 17:30:00', '#33CCCC', 'Completed', 2101),
(265, 'Disaster Recovery Drill', 'Simulate power outage recovery', '2025-09-26 09:00:00', '2025-09-26 12:00:00', '#FF3300', 'Ongoing', 2101),
(266, 'Network Upgrade', 'Upgrade backbone switches in main office', '2025-09-02 09:00:00', '2025-09-04 18:00:00', '#0080FF', 'Completed', 2103),
(267, 'Software Deployment', 'Rollout new payroll system v2.0', '2025-09-05 08:00:00', '2025-09-07 17:00:00', '#FF8000', 'Ongoing', 2103),
(268, 'Database Migration', 'Migrate HR database to cloud platform', '2025-09-08 10:00:00', '2025-09-12 18:00:00', '#400040', 'Planned', 2103),
(269, 'Server Patch Update', 'Apply critical security patches', '2025-09-03 09:00:00', '2025-09-03 14:00:00', 'Yellow', 'Completed', 2103),
(270, 'Website Redesign', 'Modernize UI and improve SEO', '2025-09-15 08:00:00', '2025-09-25 18:00:00', '#FF0080', 'Ongoing', 2103),
(271, 'Annual Fire Drill', 'Conduct fire evacuation training', '2025-09-18 15:00:00', '2025-09-18 16:00:00', '#00CC66', 'Completed', 2103),
(272, 'Printer Servicing', 'Replace toner and service printers', '2025-09-10 09:00:00', '2025-09-10 12:00:00', 'Red', 'Completed', 2103),
(273, 'Backup Validation', 'Test data recovery procedures', '2025-09-14 09:00:00', '2025-09-14 12:00:00', '#CD821D', 'Ongoing', 2103),
(274, 'Mobile App Release', 'Launch company mobile app v1.2', '2025-09-20 08:00:00', '2025-09-22 17:00:00', '#FF8080', 'Planned', 2103),
(275, 'Training Workshop', 'Cybersecurity best practices training', '2025-09-12 13:00:00', '2025-09-12 16:00:00', '#808080', 'Completed', 2103),
(276, 'System Audit', 'Audit user accounts and permissions', '2025-09-07 09:00:00', '2025-09-09 17:00:00', '#008080', 'Completed', 2103),
(277, 'Asset Tagging', 'Label and catalog all new IT assets', '2025-09-11 08:30:00', '2025-09-12 17:00:00', '#800000', 'Completed', 2103),
(278, 'Email Migration', 'Move corporate email to Exchange Online', '2025-09-22 09:00:00', '2025-09-24 18:00:00', '#FF00FF', 'Ongoing', 2103),
(279, 'Server Rack Upgrade', 'Install new power and cooling system', '2025-09-06 09:00:00', '2025-09-08 18:00:00', '#000080', 'Completed', 2103),
(280, 'Helpdesk Refresh', 'Implement new ticketing system', '2025-09-16 08:00:00', '2025-09-20 18:00:00', '#FFAA00', 'Planned', 2103),
(281, 'Cloud Backup Setup', 'Enable automated daily backups', '2025-09-23 08:00:00', '2025-09-24 18:00:00', '#336600', 'Completed', 2103),
(282, 'IT Policy Update', 'Review and distribute updated policies', '2025-09-04 08:00:00', '2025-09-04 17:00:00', '#663399', 'Completed', 2103),
(283, 'Data Center Relocation', 'Move servers to new building', '2025-09-27 09:00:00', '2025-09-30 18:00:00', '#000000', 'Planned', 2103),
(284, 'WiFi Expansion', 'Install new access points', '2025-09-13 08:30:00', '2025-09-14 17:30:00', '#33CCCC', 'Completed', 2103),
(285, 'Disaster Recovery Drill', 'Simulate power outage recovery', '2025-09-28 09:00:00', '2025-09-28 12:00:00', '#FF3300', 'Ongoing', 2103),
(286, 'Software Training', 'Provide Excel advanced training', '2025-09-09 13:00:00', '2025-09-09 16:00:00', '#666666', 'Completed', 2103),
(287, 'Document Digitization', 'Scan and archive old files', '2025-09-21 08:00:00', '2025-09-23 18:00:00', '#0099CC', 'Completed', 2103),
(288, 'Patch Management', 'Automated patch system rollout', '2025-09-19 08:00:00', '2025-09-20 17:00:00', '#800080', 'Completed', 2103),
(289, 'Project Kickoff', 'Kickoff meeting for ERP upgrade', '2025-09-25 10:00:00', '2025-09-25 12:00:00', '#CC6600', 'Planned', 2103),
(290, 'VPN Expansion', 'Add new VPN capacity for remote workers', '2025-09-26 08:00:00', '2025-09-27 18:00:00', '#003366', 'Ongoing', 2103),
(291, 'Printer Upgrade', 'Deploy new multifunction printers', '2025-09-29 09:00:00', '2025-09-29 17:00:00', '#990000', 'Completed', 2103),
(292, 'Work From Home Policy', 'Introduce updated guidelines', '2025-09-17 08:00:00', '2025-09-17 17:00:00', '#339933', 'Completed', 2103),
(293, 'Power Generator Test', 'Monthly power generator check', '2025-09-30 10:00:00', '2025-09-30 12:00:00', '#FF9999', 'Completed', 2103),
(294, 'Internal Audit', 'Quarterly IT audit', '2025-10-01 09:00:00', '2025-10-03 18:00:00', '#9966CC', 'Ongoing', 2103),
(295, 'New Hire Orientation', 'Orientation session for IT interns', '2025-10-02 08:00:00', '2025-10-02 12:00:00', '#6699FF', 'Completed', 2103),
(296, 'VoIP System Upgrade', 'Upgrade phones to VoIP', '2025-10-05 08:00:00', '2025-10-06 17:00:00', '#FF6600', 'Planned', 2103),
(297, 'Quarterly Maintenance', 'Routine maintenance of hardware', '2025-10-07 08:00:00', '2025-10-07 17:00:00', '#330000', 'Completed', 2103),
(298, 'Team Building', 'IT Department bonding activity', '2025-10-04 09:00:00', '2025-10-04 17:00:00', '#00FF99', 'Completed', 2103),
(299, 'Power Upgrade', 'Replace UPS systems', '2025-10-08 08:00:00', '2025-10-10 18:00:00', '#003300', 'Planned', 2103),
(300, 'AntiVirus Rollout', 'Deploy new antivirus software', '2025-10-09 09:00:00', '2025-10-09 17:00:00', '#999999', 'Completed', 2103),
(301, 'ERP Upgrade Phase 2', 'Continue ERP implementation', '2025-10-11 08:00:00', '2025-10-15 18:00:00', '#FF3300', 'Ongoing', 2103),
(302, 'Laptop Refresh', 'Distribute laptops to employees', '2025-10-12 08:00:00', '2025-10-13 17:00:00', '#009933', 'Completed', 2103),
(303, 'Server Backup Migration', 'Move backups to offsite location', '2025-10-14 09:00:00', '2025-10-14 12:00:00', '#0066CC', 'Completed', 2103),
(304, 'Mobile Policy Update', 'Update mobile usage policy', '2025-10-15 08:00:00', '2025-10-15 17:00:00', '#FFCC00', 'Completed', 2103),
(305, 'Network Security Audit', 'Full penetration testing', '2025-10-16 08:00:00', '2025-10-18 18:00:00', '#660066', 'Planned', 2103),
(306, 'Datacenter Cooling Test', 'Test cooling and airflow systems', '2025-10-19 09:00:00', '2025-10-19 12:00:00', '#00CCCC', 'Completed', 2103),
(307, 'Knowledge Sharing', 'Weekly IT tech talk', '2025-10-20 14:00:00', '2025-10-20 15:00:00', '#3333FF', 'Completed', 2103),
(308, 'ERP Training', 'Train finance staff on ERP system', '2025-10-21 09:00:00', '2025-10-21 12:00:00', '#993333', 'Completed', 2103),
(309, 'Incident Response Drill', 'Simulated cyberattack response', '2025-10-22 08:00:00', '2025-10-22 11:00:00', '#FF6699', 'Ongoing', 2103),
(310, 'Database Tuning', 'Optimize queries and indexes', '2025-10-23 09:00:00', '2025-10-23 17:00:00', '#6666FF', 'Completed', 2103),
(311, 'Cloud Billing Review', 'Analyze cloud cost efficiency', '2025-10-24 08:00:00', '2025-10-24 17:00:00', '#9900CC', 'Completed', 2103),
(312, 'System Monitoring Upgrade', 'Implement new monitoring tools', '2025-10-25 09:00:00', '2025-10-27 18:00:00', '#FF9966', 'Planned', 2103),
(313, 'User Training Session', 'Train staff on collaboration tools', '2025-10-26 13:00:00', '2025-10-26 15:00:00', '#444444', 'Completed', 2103),
(314, 'Data Classification', 'Tag and classify sensitive data', '2025-10-28 09:00:00', '2025-10-28 12:00:00', '#00FFCC', 'Completed', 2103),
(315, 'Printer Relocation', 'Move printers to new offices', '2025-10-29 08:00:00', '2025-10-29 12:00:00', '#FF0000', 'Completed', 2103),
(316, 'WiFi Survey', 'Perform wireless coverage survey', '2025-10-30 09:00:00', '2025-10-30 12:00:00', '#3399FF', 'Completed', 2103);

-- --------------------------------------------------------

--
-- Table structure for table `licenses`
--

CREATE TABLE `licenses` (
  `id` int(11) NOT NULL,
  `license_key` varchar(255) NOT NULL,
  `assigned_to` varchar(255) DEFAULT NULL,
  `password` varchar(250) NOT NULL,
  `department` varchar(250) NOT NULL,
  `issue_date` datetime DEFAULT current_timestamp(),
  `expiry_date` datetime DEFAULT NULL,
  `is_active` tinyint(1) DEFAULT 1,
  `hwid` varchar(255) DEFAULT NULL,
  `department_id` int(250) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

--
-- Dumping data for table `licenses`
--

INSERT INTO `licenses` (`id`, `license_key`, `assigned_to`, `password`, `department`, `issue_date`, `expiry_date`, `is_active`, `hwid`, `department_id`) VALUES
(9, '85ee87c6f2f23861967f', 'andrew', '', '', '2025-08-24 21:00:57', '2025-12-31 00:00:00', 0, NULL, 1),
(10, '47836fc571b9bc6cb164', 'andrew', '', '', '2025-08-24 21:01:17', '2025-12-31 00:00:00', 0, NULL, 1),
(11, 'd6bd25cdc58c51a8c30f', 'saint.alter', '', '', '2025-08-24 21:02:07', '2025-08-30 00:00:00', 0, NULL, 1),
(12, '27465ff0cfc6f14515da', 'saint.p4bs', '', '', '2025-08-24 21:03:16', '2025-12-25 00:00:00', 0, NULL, 1),
(13, '46deae0c36f775dc8e4a', 'saint.p4bs1', '', '', '2025-08-24 21:03:55', '2025-12-31 00:00:00', 0, NULL, 1),
(14, '268CAEB15818494DAB18', 'troy', '', '', '2025-08-24 23:09:01', '2025-08-30 00:00:00', 0, NULL, 1),
(15, 'C556BA6EF20F4D389FC6', 'pabby', '', '', '2025-08-24 23:35:40', '2025-08-30 00:00:00', 1, '178BFBFF00860F81', 1),
(16, '4661B8853D6348EC971E', 'hello', '', '', '2025-08-24 23:39:29', '2025-08-25 00:00:00', 0, NULL, 1),
(17, 'CE4FC14F81ED40819441', 'pabby2', '', '', '2025-08-24 23:41:22', '2025-08-30 00:00:00', 1, '178BFBFF00860F81', 1),
(18, '7EE3CA7C9CA64867ACDB', 'pabby23', '', '', '2025-08-24 23:44:05', '2025-08-30 00:00:00', 0, NULL, 1),
(19, 'FDB2BC8AFC4644F8808F', 'awdawd', '', '', '2025-08-24 23:46:39', '2025-08-30 00:00:00', 0, NULL, 1),
(20, 'EEF6FDDB0A5F4296A3FA', 'awdawd', '', '', '2025-08-24 23:48:32', '2025-08-30 00:00:00', 0, NULL, 1),
(21, 'E9F0F04196414BFC83B7', 'awdawd', '', '', '2025-08-24 23:48:49', '2025-08-22 00:00:00', 0, NULL, 1),
(22, '433EA902EA974909A0D9', 'awdawd', '', '', '2025-08-24 23:49:14', '2025-08-22 00:00:00', 0, NULL, 1),
(23, 'A336F665ED124CA0A2D3', 'awdawd', '', '', '2025-08-24 23:49:31', '2025-09-30 00:00:00', 0, NULL, 1),
(24, 'EB9E5ABAC04B48C68C4B', 'awdawdawd', '', '', '2025-08-24 23:50:26', '2025-08-30 00:00:00', 0, NULL, 1),
(25, 'DA63F2CCCA674B7E80A7', 'awdawdawd', '', '', '2025-08-24 23:50:38', '2025-08-30 00:00:00', 0, NULL, 1),
(26, '9B4173AA6FC04162B6B5', 'awdawdawd', '', '', '2025-08-24 23:50:46', '2025-08-30 00:00:00', 0, NULL, 1),
(28, '3BE2933B57CF469C9E63', 'S41NT', '04252002', 'FMESD', '2025-08-26 15:11:37', '9999-12-25 00:00:00', 1, '178BFBFF00860F81', 1),
(29, 'AF6EFD03DC514A838602', 'jesxza', '', 'FMESD', '2025-08-27 14:46:59', '2035-12-25 00:00:00', 1, '178BFBFF00860F81', 1),
(30, 'F9EF2268B28E4CFF8245', 'jesxzamine', '', 'FMESD', '2025-08-27 16:20:40', '9999-12-25 00:00:00', 1, '178BFBFF00860F82', 2),
(31, '6D4475BD646740B4A051', 'Jesxza1', '', 'Property', '2025-08-28 10:44:11', '2030-12-25 00:00:00', 1, NULL, 1),
(32, 'F5E567EAE72947D9B8BE', 'Jesxzamine', '', 'FMESD', '2025-08-28 11:47:27', '2025-12-25 00:00:00', 1, '178BFBFF00860F81', 1),
(33, 'FA55A11567144CEAAEC1', 'pabbyrawr', '', 'NICU', '2025-08-29 10:53:13', '9999-12-31 23:59:59', 1, '178BFBFF00860F81', 1),
(34, '0C6F319501FA4BBFA9EA', 'customer', '', 'Property', '2025-08-29 11:41:00', '9999-12-31 23:59:59', 1, NULL, 1),
(35, '4A04B30FE2AB489F8ED7', 'customer2', '', 'Property', '2025-08-29 13:11:10', '9999-12-31 23:59:59', 1, NULL, 1),
(36, '4A51E769B9DF4FA3B6B1', 'customer1', '', 'FMESD', '2025-08-29 13:14:32', '9999-12-31 23:59:59', 1, NULL, 1),
(37, 'A46209BB6B4C45ABA827', 'customer1', '', 'Property', '2025-08-29 13:21:59', '9999-12-31 23:59:59', 1, NULL, 1),
(38, '9D4FFA82D915410BBC41', 'customer1', '', 'Property', '2025-08-29 13:27:28', '9999-12-31 23:59:59', 1, NULL, 1),
(39, 'C064811210F040939FE9', 'customer1', '', 'Property', '2025-08-29 13:27:43', '9999-12-31 23:59:59', 1, NULL, 1),
(40, '7879E71999FD42DD84A2', 'hello', '', 'FMESD', '2025-09-04 10:29:53', '9999-12-31 23:59:59', 1, NULL, 1),
(41, '2572248D5403428F8E1B', 'chen.pro', '', 'FMESD', '2025-09-04 13:54:35', '9999-12-31 23:59:59', 1, '178BFBFF00860F81', 2101),
(42, 'B6F1E08220B8419397E3', 'chen.nicu', '', 'NICU', '2025-09-04 14:02:56', '9999-12-31 23:59:59', 1, '178BFBFF00860F81', 2106),
(43, 'F727BDB6831642699482', 'sample', '', 'Admin', '2025-09-04 15:28:40', '9999-12-31 23:59:59', 1, NULL, 2104);

--
-- Indexes for dumped tables
--

--
-- Indexes for table `clients`
--
ALTER TABLE `clients`
  ADD PRIMARY KEY (`id`),
  ADD KEY `DepartmentId` (`DepartmentId`);

--
-- Indexes for table `departments`
--
ALTER TABLE `departments`
  ADD PRIMARY KEY (`DepartmentId`);

--
-- Indexes for table `jobs`
--
ALTER TABLE `jobs`
  ADD PRIMARY KEY (`id`),
  ADD KEY `fk_jobs_departments` (`DepartmentId`);

--
-- Indexes for table `licenses`
--
ALTER TABLE `licenses`
  ADD PRIMARY KEY (`id`),
  ADD UNIQUE KEY `license_key` (`license_key`),
  ADD KEY `fk_licenses_departments` (`department_id`);

--
-- AUTO_INCREMENT for dumped tables
--

--
-- AUTO_INCREMENT for table `clients`
--
ALTER TABLE `clients`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=7;

--
-- AUTO_INCREMENT for table `departments`
--
ALTER TABLE `departments`
  MODIFY `DepartmentId` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=2109;

--
-- AUTO_INCREMENT for table `jobs`
--
ALTER TABLE `jobs`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=317;

--
-- AUTO_INCREMENT for table `licenses`
--
ALTER TABLE `licenses`
  MODIFY `id` int(11) NOT NULL AUTO_INCREMENT, AUTO_INCREMENT=44;

--
-- Constraints for dumped tables
--

--
-- Constraints for table `clients`
--
ALTER TABLE `clients`
  ADD CONSTRAINT `clients_ibfk_1` FOREIGN KEY (`DepartmentId`) REFERENCES `departments` (`DepartmentId`);

--
-- Constraints for table `jobs`
--
ALTER TABLE `jobs`
  ADD CONSTRAINT `fk_jobs_departments` FOREIGN KEY (`DepartmentId`) REFERENCES `departments` (`DepartmentId`) ON DELETE CASCADE ON UPDATE CASCADE;

--
-- Constraints for table `licenses`
--
ALTER TABLE `licenses`
  ADD CONSTRAINT `fk_licenses_departments` FOREIGN KEY (`department_id`) REFERENCES `departments` (`DepartmentId`) ON DELETE CASCADE ON UPDATE CASCADE;
COMMIT;

/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
